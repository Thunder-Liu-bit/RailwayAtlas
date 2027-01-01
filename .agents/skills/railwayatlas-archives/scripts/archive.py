"""Inventory RailwayAtlas .db files and optionally copy verified bytes to a fresh directory."""

import argparse
from contextlib import closing
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sqlite3
import stat
import sys
from tempfile import TemporaryDirectory


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def digest(path):
    sha = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            sha.update(chunk)
    return sha.hexdigest()


def checksums(path):
    result = {}
    if path:
        for line in path.read_text("utf-8-sig").splitlines():
            if not line.strip():
                continue
            m = re.fullmatch(r"([a-fA-F0-9]{64})\s+\*?(.+)", line)
            require(m, "校验表格式无效")
            name = m[2].casefold()
            if name.endswith(".db"):
                require(name not in result, "校验表中数据库名称重复")
                result[name] = (m[2], m[1].lower())
        require(result, "校验表没有 .db 条目")
    return result


def linked(path):
    s = path.lstat()
    return stat.S_ISLNK(s.st_mode) or bool(getattr(s, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT)


def stable(path):
    require(not linked(path) and stat.S_ISREG(path.lstat().st_mode), "跳过链接或非普通文件")
    for suffix in ("-wal", "-shm", "-journal", ".lock", ".publish.lock"):
        require(not os.path.lexists(str(path) + suffix), "存在伴随文件 " + suffix + "，请先关闭写入程序并导出快照")
    s = path.stat()
    require(s.st_size > 0, "空文件（0 字节）")
    return s.st_dev, s.st_ino, s.st_size, s.st_mtime_ns


def basic_check(path):
    # Inspect only a closed standalone file. No migration, journal recovery or extension loading.
    with closing(sqlite3.connect(path.as_uri() + "?mode=ro&immutable=1", uri=True)) as db:
        db.execute("pragma trusted_schema=off")
        db.execute("pragma query_only=on")
        db.execute("pragma temp_store=memory")
        require(db.execute("pragma user_version").fetchone() == (1,), "不支持的 user_version")
        unsafe = db.execute("""select 1 from sqlite_schema where type in ('trigger','view')
                               or upper(sql) like 'CREATE VIRTUAL TABLE%' limit 1""").fetchone()
        require(not unsafe, "含视图、触发器或虚拟表")
        require(db.execute("pragma quick_check").fetchone() == ("ok",), "SQLite 检查失败")
        require(not db.execute("pragma foreign_key_check").fetchone(), "外键失效")
        db.row_factory = sqlite3.Row
        meta = db.execute("select * from meta limit 2").fetchall()
        require(len(meta) == 1, "缺少唯一元信息")
        row = dict(meta[0])
        require(isinstance(row.get("title"), str) and row["title"].strip(), "标题为空")
        fields = {k: str(row.get(k) or "") for k in ("title", "date", "author", "version")}
        db.execute("select province,city from admin_city limit 0")
        db.execute("select code,name,py,short,province,city from station limit 0")
        db.execute("select id,numbers,kind from trip limit 0")
        db.execute("select id,seq,code,arr,dep,number from stop limit 0")
        for table in ("station", "trip", "stop"):
            fields[table + "s"] = db.execute("select count(*) from " + table).fetchone()[0]
        require(fields["trips"] and fields["stops"], "无运行记录，空白图或未完成草稿请单独保存")
        orphan = db.execute("""select 1 from stop s left join trip t on t.id=s.id
                            left join station a on a.code=s.code where t.id is null or a.code is null limit 1""")
        require(not orphan.fetchone(), "存在无效车次或站码引用")
        # Catch common unfinished drafts without treating this inventory as Editor validation.
        invalid = db.execute("""select t.id from trip t left join stop s on t.id=s.id group by t.id
            having count(s.seq)<2 or min(s.seq)<>0 or max(s.seq)<>count(s.seq)-1
            or count(distinct s.seq)<>count(s.seq) or count(s.arr)<>count(s.seq)-1
            or count(s.dep)<>count(s.seq)-1 or count(case when s.seq=0 then s.arr end)>0
            or max(case when s.dep is null then s.seq end)<>max(s.seq) limit 1""")
        require(not invalid.fetchone(), "站序或首末站时刻异常，请用 Editor 检查副本")
        return fields


def date_group(value):
    if re.fullmatch(r"[0-9]{8}", value):
        try:
            datetime.strptime(value, "%Y%m%d")
            return value
        except ValueError:
            pass
    return "undated"


def candidates(source, recursive):
    if not source.is_dir():
        require(source.suffix.lower() == ".db", "请指定 .db 文件或目录")
        yield source
        return
    for path in sorted(source.iterdir(), key=lambda p: p.name):
        if not linked(path) and path.is_dir():
            if recursive:
                yield from candidates(path, True)
        elif path.suffix.lower() == ".db":
            yield path


def copy_verified(src, dest, expected, identity):
    dest.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=dest.parent) as work:
        tmp = Path(work) / "pending"
        with src.open("rb") as reader, tmp.open("xb") as writer:
            shutil.copyfileobj(reader, writer)
        require(stable(src) == identity and digest(tmp) == expected, "复制时原件变化或摘要不符")
        require(not os.path.lexists(dest), "目标文件已存在")
        tmp.rename(dest)


def run(source, output=None, recursive=False, sums=None):
    require(not linked(source), "输入路径不能是链接")
    source = source.resolve(strict=True)
    trusted = checksums(sums)
    if output is not None:
        require(not os.path.lexists(output), "请指定尚不存在的输出目录")
        output = output.resolve()
        require(not output.is_relative_to(source), "输出必须在所选输入目录以外")
        output.mkdir(parents=True, exist_ok=False)
    base = source if source.is_dir() else source.parent
    seen, rows = {}, []
    for path in candidates(source, recursive):
        item = {"source": path.relative_to(base).as_posix()}
        rows.append(item)
        try:
            identity = stable(path)
            sha = item["sha256"] = digest(path)
            item["matched_as"] = [name for name, h in trusted.values() if h == sha]
            expected = trusted.get(path.name.casefold())
            require(expected is None or expected[1] == sha, "与校验表同名但摘要不符")
            item.update(basic_check(path))
            require(stable(path) == identity, "读取期间文件发生变化")
            item["group"] = "matched" if item["matched_as"] else "unverified"
            if sha in seen:
                first = seen[sha]
                item["duplicate_of"] = first["source"]
                if output:
                    item["copy"] = first["copy"]
            elif output:
                label = re.sub(r"[^\w-]+", "_", item["title"])[:30]
                target = output / item["group"] / date_group(item["date"]) / f"Railway-{label}-{sha[:16]}.db"
                copy_verified(path, target, sha, identity)
                item["copy"] = target.relative_to(output).as_posix()
            seen.setdefault(sha, item)
        except (OSError, sqlite3.Error, ValueError) as exc:
            item["skipped"] = str(exc)
    skipped = sum("skipped" in r for r in rows)
    report = {"files": len(rows), "unique": len(seen), "duplicates": len(rows)-skipped-len(seen),
              "skipped": skipped, "copied": len(seen) if output else 0, "items": rows}
    if output:
        with (output / "inventory.json").open("x", encoding="utf-8") as stream:
            json.dump(report, stream, ensure_ascii=False, indent=2)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help=".db 文件或存档目录")
    parser.add_argument("--recursive", action="store_true", help="包含输入目录下的子目录")
    parser.add_argument("--sums", type=Path, help="可信来源的 SHA256SUMS.txt")
    parser.add_argument("--output", type=Path, help="新建外部目录并整理副本，省略时只盘点")
    args = parser.parse_args()
    try:
        report = run(**vars(args))
    except (OSError, ValueError) as exc:
        parser.error(str(exc))
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 1 if report["skipped"] or not report["files"] else 0


if __name__ == "__main__":
    sys.exit(main())

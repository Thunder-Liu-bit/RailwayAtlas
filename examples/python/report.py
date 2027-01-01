"""Read-only RailwayAtlas timetable statistics. See examples/README.md."""

import argparse
import hashlib
import sqlite3
from contextlib import closing, contextmanager
from pathlib import Path

SQL = Path(__file__).resolve().parents[1] / "sql"


@contextmanager
def open_pack(path):
    uri = path.resolve(strict=True).as_uri() + "?mode=ro"
    with closing(sqlite3.connect(uri, uri=True)) as db:
        db.execute("PRAGMA trusted_schema=OFF")
        db.execute("PRAGMA query_only=ON")
        db.row_factory = sqlite3.Row
        if db.execute("PRAGMA user_version").fetchone()[0] != 1:
            raise ValueError("需要 user_version=1 的运行图")
        tables = {r[0] for r in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
        if not {"meta", "trip", "stop", "station", "admin_city", "admin_province"} <= tables:
            raise ValueError("示例需要包含六张表的完整运行图。旧包请先用 Editor 导出副本。")
        yield db


def query(db, name):
    return db.execute((SQL / (name + ".sql")).read_text(encoding="utf-8"))


def check_report(db, digest, summary, bjp, longest):
    raw = db.execute("""
        SELECT (SELECT COUNT(*) FROM trip), COUNT(*), COUNT(DISTINCT code),
               (SELECT COUNT(*) FROM station), (SELECT COUNT(*) FROM admin_city),
               COUNT(CASE WHEN code = 'BJP' THEN 1 END)
        FROM stop
    """).fetchone()
    observed = (summary["列车"], summary["停站"], summary["有停站的站码"],
                summary["目录站"], summary["目录市"], sum(bjp))
    if tuple(raw) != observed:
        raise ValueError(f"汇总与原表不一致 {observed} / {tuple(raw)}")

    # Match published files by bytes. A personal copy may share the same title or date.
    expected = {
        "ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26":
            (10325, 98119, 241, 933, 345, 34699, (117, 30, 4), 5005),
        "454c7ba8677ca7efc9d9d92ccbfd6535c5554e0c2e5b889e3e205537926a15d6":
            (13281, 121211, 508, 1074, 346, 36281, (152, 39, 3), 4974),
    }
    if digest in expected:
        actual = (summary["列车"], summary["停站"], summary["夜间始发"], summary["跨日"],
                  summary["有停站的市"], summary["直达方向"], bjp, longest)
        if actual != expected[digest]:
            raise ValueError(f"与 v0.2.0 基准不一致 {actual} / {expected[digest]}")
        print("OK · 汇总与原表一致，符合 v0.2.0 基准")
    else:
        print("OK · 汇总与原表一致，未匹配 v0.2.0 基准")


def report(path, check):
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    with open_pack(path) as db:
        meta = db.execute("SELECT title, version, date FROM meta").fetchone()
        print(f"\n{meta['title']} · {meta['version']} · 始发日 {meta['date']}")
        print("SHA-256", digest)
        stations = list(query(db, "stations"))
        areas = list(query(db, "coverage"))
        night = query(db, "night").fetchone()
        longest = query(db, "longest").fetchone()
        days = list(query(db, "station_days"))
        edges = list(query(db, "city_edges"))
        served = {s["code"] for s in stations if s["calls"]}
        summary = {
            "列车": night["trips"], "停站": sum(s["calls"] for s in stations),
            "夜间始发": night["night_starts"], "跨日": night["overnight_trips"],
            "目录站": sum(a["stations"] for a in areas), "有停站的站码": len(served),
            "目录市": sum(a["cities"] for a in areas),
            "有停站的市": sum(a["served_cities"] for a in areas), "直达方向": len(edges),
        }
        print(" · ".join(f"{name} {count}" for name, count in summary.items()))
        print("按停靠趟数排名前五", [(s["code"], s["name"], s["trips"]) for s in stations[:5]])
        print("BJP（偏移天数，记录数）", [tuple(r) for r in days])
        if longest:
            print("最长全程", longest["numbers"], longest["minutes"], "分钟")
        if edges:
            print("直达趟数最多的方向（起省，起市，迄省，迄市，趟数）", tuple(edges[0]))
        if check:
            check_report(db, digest, summary, tuple(r["calls"] for r in days),
                         longest["minutes"] if longest else None)
        return summary, served


def main():
    parser = argparse.ArgumentParser(description="只读分析 RailwayAtlas 运行图")
    parser.add_argument("pack", type=Path, help="本次分析的 .db 文件")
    parser.add_argument("--compare", type=Path, help="另一个 .db 文件，差值按主图减对照图计算")
    parser.add_argument("--check", action="store_true", help="核对原表总数与已知成品的统计基准")
    args = parser.parse_args()
    try:
        current, codes = report(args.pack, args.check)
        if args.compare:
            base, previous = report(args.compare, args.check)
            print("\n主图 − 对照图")
            print(" · ".join(f"{k} {v - base[k]:+d}" for k, v in current.items()))
            print("停站表中的站码 · 两图共有", len(codes & previous),
                  "· 仅主图", len(codes - previous), "· 仅对照图", len(previous - codes))
    except (OSError, ValueError, sqlite3.Error) as exc:
        parser.error(str(exc))


if __name__ == "__main__":
    main()

"""Run the packaged skill against synthetic files. Never open a personal archive."""

import hashlib
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile
import unittest
import zipfile


ROOT = Path(__file__).resolve().parents[1]


def checksum(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def sample(path, title="示例", date="20270101"):
    db = sqlite3.connect(path)
    try:
        db.executescript("""
            pragma user_version=1;
            create table meta(title text,date text);
            create table admin_city(province text,city text);
            insert into admin_city values('甲','乙');
            create table station(code text primary key,name text,py text,short text,province text,city text);
            insert into station values ('A','桥','','','甲','乙'),('B','桥','','','甲','乙');
            create table trip(id text primary key,numbers text,kind text);
            insert into trip values('test','V8/N7','V');
            create table stop(id text,seq integer,code text,arr integer,dep integer,number text);
            insert into stop values('test',0,'A',null,1423,'V8'),('test',1,'B',1452,null,'N7');
        """)
        db.execute("insert into meta values (?,?)", (title, date))
        db.commit()
    finally:
        db.close()


class ArchiveTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name)
        self.src = self.base / "混合 案例"
        self.src.mkdir()
        self.out = self.base / "output"
        bundle = self.base / "skill.zip"
        subprocess.run([sys.executable, ROOT / "scripts/package_skill.py", bundle], check=True)
        with zipfile.ZipFile(bundle) as z:
            self.assertEqual(len(z.namelist()), 5)
            self.assertFalse(any(p.endswith(".db") for p in z.namelist()))
            z.extractall(self.base)
        self.script = self.base / "railwayatlas-archives/scripts/archive.py"

    def scan(self, *args, code=0):
        before = {p: (checksum(p), p.stat().st_mtime_ns) for p in self.src.rglob("*") if p.is_file()}
        run = subprocess.run([sys.executable, "-X", "utf8", self.script, self.src, *args],
                             encoding="utf8", capture_output=True)
        self.assertEqual(run.returncode, code, run.stderr or run.stdout)
        after = {p: (checksum(p), p.stat().st_mtime_ns) for p in self.src.rglob("*") if p.is_file()}
        self.assertEqual(before, after)
        return json.loads(run.stdout) if run.stdout else None

    def test_inventory_and_copy(self):
        a = self.src / "renamed.db"
        sample(a)
        (self.src / "identical.DB").write_bytes(a.read_bytes())
        sub = self.src / "nested"
        sub.mkdir()
        sample(sub / a.name, "../personal", "自由设定")
        sums = self.base / "SHA256SUMS.txt"
        sums.write_text(checksum(a) + "  release.db\n")
        self.assertEqual(self.scan()["files"], 2)
        self.assertFalse(self.out.exists())
        result = self.scan("--sums", sums, "--output", self.out, "--recursive")
        self.assertEqual([result[k] for k in ("files", "unique", "duplicates", "copied")], [3, 2, 1, 2])
        self.assertEqual({r["group"] for r in result["items"]}, {"matched", "unverified"})
        self.assertEqual(len(list((self.out / "unverified/undated").glob("*.db"))), 1)
        self.assertEqual(json.loads((self.out / "inventory.json").read_text("utf8")), result)
        for row in result["items"]:
            target = (self.out / row["copy"]).resolve()
            self.assertTrue(target.is_relative_to(self.out.resolve()))
            self.assertEqual(checksum(target), row["sha256"])
        self.scan("--output", self.out, code=2)
        self.scan("--output", self.src / "nested-output", code=2)
        self.assertFalse((self.src / "nested-output").exists())

    def test_invalid_pending_and_conflicting(self):
        self.scan(code=1)
        (self.src / "bad.db").write_bytes(b"not a database")
        (self.src / "zero.db").touch()
        sample(self.src / "open.db")
        (self.src / "open.db-wal").touch()
        a = self.src / "release.db"
        sample(a)
        sums = self.base / "SHA256SUMS.txt"
        sums.write_text("0" * 64 + "  release.db\n" + checksum(a) + "  another.db\n")
        result = self.scan("--sums", sums, "--output", self.out, code=1)
        self.assertEqual(result["skipped"], 4)
        self.assertEqual(result["copied"], 0)
        conflict = next(r for r in result["items"] if r["source"] == "release.db")
        self.assertEqual(conflict["matched_as"], ["another.db"])
        self.assertFalse(list(self.out.rglob("*.db")))


if __name__ == "__main__":
    unittest.main()

"""Build a standalone archive from the repository's Codex skill, without local data."""

import argparse
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
SKILL = ROOT / ".agents" / "skills" / "railwayatlas-archives"


def pack(target):
    files = {
        "SKILL.md": SKILL / "SKILL.md",
        "agents/openai.yaml": SKILL / "agents/openai.yaml",
        "scripts/archive.py": SKILL / "scripts/archive.py",
        "references/conversion.md": SKILL / "references/conversion.md",
        "LICENSE": ROOT / "LICENSE",
    }
    data = {f"{SKILL.name}/{name}": path.read_bytes() for name, path in files.items()}
    target.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(target, "x") as bundle:
        for name, content in data.items():
            info = ZipInfo(name)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            bundle.writestr(info, content, compress_type=ZIP_DEFLATED)
    with ZipFile(target) as bundle:
        if {name: bundle.read(name) for name in bundle.namelist()} != data:
            raise ValueError("Skill 内容校验失败")
    print(target)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, nargs="?", default=ROOT / "artifacts" / f"{SKILL.name}.zip")
    options = parser.parse_args()
    try:
        pack(options.output)
    except FileExistsError:
        parser.error("输出文件已存在，请指定新的 ZIP 路径")

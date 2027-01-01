"""Check relative Markdown file links against the index, including case on Windows."""

from pathlib import Path
import posixpath
import re
import subprocess
from urllib.parse import unquote, urlsplit

root = Path(__file__).resolve().parents[1]
files = set(subprocess.check_output(["git", "ls-files", "-z"], cwd=root).decode("utf8").split("\0"))
files.discard("")
errors = []
for name in sorted(files):
    if not name.endswith(".md"):
        continue
    text = (root / name).read_text("utf-8-sig")
    for link in re.findall(r"\]\(([^\s)]+)\)", text):
        url = urlsplit(link)
        if url.scheme or not url.path:
            continue
        target = posixpath.normpath(posixpath.join(posixpath.dirname(name), unquote(url.path)))
        if target not in files and not any(f.startswith(target + "/") for f in files):
            errors.append(f"{name} -> {link}")
if errors:
    raise SystemExit("\n".join(errors))
print("OK: local Markdown file links")

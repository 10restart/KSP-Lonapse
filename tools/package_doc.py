#!/usr/bin/env python3
"""Copies a Markdown file into GameData/Lonapse and turns its relative links into full GitHub links.

The zip doesn't have the docs, audio and runtime folders, so a relative link would lead nowhere for a player.
Used by build.sh, package.sh and the release workflow.

Usage: python3 -I tools/package_doc.py <source.md> <target.md>
"""
import posixpath
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
BLOB = "https://github.com/D3rpyy/KSP-Lonapse/blob/main/"
RAW = "https://raw.githubusercontent.com/D3rpyy/KSP-Lonapse/main/"


def absolute(link, folder, base):
    if link.startswith("#") or re.match(r"[a-z][a-z0-9+.-]*:", link, re.I):
        return link
    path, mark, anchor = link.partition("#")
    full = posixpath.normpath(posixpath.join(folder, path))
    if full.startswith("..") or not (REPO / full).exists():
        sys.exit("ERROR: dead link %s" % link)
    return base + full + mark + anchor


def convert(text, folder):
    text = re.sub(r'\b(src|srcset)="([^"]+)"', lambda m: '%s="%s"' % (m[1], absolute(m[2], folder, RAW)), text)
    text = re.sub(r"(!\[[^\]]*\]\()([^)\s]+)", lambda m: m[1] + absolute(m[2], folder, RAW), text)
    return re.sub(r"(\]\()([^)\s]+)", lambda m: m[1] + absolute(m[2], folder, BLOB), text)


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    source = Path(sys.argv[1]).resolve()
    folder = source.parent.relative_to(REPO).as_posix()
    text = source.read_text(encoding="utf-8")
    Path(sys.argv[2]).write_text(convert(text, folder), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()

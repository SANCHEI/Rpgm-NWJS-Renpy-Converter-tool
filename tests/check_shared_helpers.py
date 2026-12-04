# -*- coding: utf-8 -*-
"""Fail when intentionally duplicated helpers drift between Unity scripts.

extract_unity.py and unity_text_lab.py intentionally share helpers
(text_asset_extension, extension sniffing, safe_getattr, ...). When one
changes, both must change in the same change. This check parses both files
with ast and compares the source of every top-level function that exists in
both files, so drift cannot slip through silently.
"""
from __future__ import print_function

import ast
import pathlib
import sys


ROOT = pathlib.Path(__file__).resolve().parents[1]

# Deliberate differences that are not drift (keep this list short).
# archive_output_dir/collect_files/extract_archive/main/write_unity_diagnostics
# are tool-specific in each script despite sharing a name.
ALLOWED = {
    "archive_output_dir",
    "collect_files",
    "extract_archive",
    "main",
    "write_unity_diagnostics",
}


def function_sources(path):
    text = path.read_text(encoding="utf-8")
    tree = ast.parse(text)
    sources = {}
    for node in tree.body:
        if isinstance(node, ast.FunctionDef):
            segment = ast.get_source_segment(text, node)
            if segment:
                sources[node.name] = "\n".join(line.rstrip() for line in segment.splitlines())
    return sources


def main():
    extract = function_sources(ROOT / "source" / "scripts" / "extract_unity.py")
    text_lab = function_sources(ROOT / "source" / "tools" / "UnityTextLab" / "unity_text_lab.py")
    shared = sorted(set(extract) & set(text_lab))
    drifted = []
    for name in shared:
        if name in ALLOWED:
            continue
        if extract[name] != text_lab[name]:
            drifted.append(name)
    if drifted:
        print("DRIFTED shared helpers between extract_unity.py and unity_text_lab.py:")
        for name in drifted:
            print("  " + name)
        return 1
    print("shared-helpers=ok ({} checked)".format(len(shared)))
    return 0


if __name__ == "__main__":
    sys.exit(main())

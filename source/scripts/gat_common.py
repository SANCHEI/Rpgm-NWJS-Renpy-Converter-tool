# -*- coding: utf-8 -*-
"""Helpers shared by the engine extraction scripts.

The application writes this file next to every script it runs, see
source/Runtime/PythonScriptWriter.cs.
"""
from __future__ import print_function

import base64
import os


def normalize_name(value):
    """Turn an archive entry name into a safe relative path."""
    value = value.replace("\\", "/")
    parts = []
    for part in value.split("/"):
        if not part or part == ".":
            continue
        if part == "..":
            raise ValueError("Archive entry escapes the output folder.")
        clean = "".join(char for char in part if char not in '<>:"|?*\0')
        parts.append(clean or "asset")
    return os.path.join(*parts) if parts else "asset"


def safe_output_path(root, relative, normalize=normalize_name):
    """Join relative onto root and refuse results outside of root."""
    root = os.path.abspath(root)
    candidate = os.path.abspath(os.path.join(root, normalize(relative)))
    if candidate != root and not candidate.startswith(root + os.sep):
        raise ValueError("Archive entry escapes the output folder.")
    return candidate


def unique_path(path):
    """Return (free_path, renamed) without overwriting existing files."""
    if not os.path.exists(path):
        return path, False
    stem, extension = os.path.splitext(path)
    suffix = 2
    while True:
        candidate = "{} ({}){}".format(stem, suffix, extension)
        if not os.path.exists(candidate):
            return candidate, True
        suffix += 1


def normalize_key(value):
    """Accept a 256-bit key as hex or base64 and return it as hex, else None."""
    value = value.strip().strip("\"'")
    if value.lower().startswith("0x"):
        value = value[2:]
    if not value:
        return None
    try:
        decoded = bytes.fromhex(value) if len(value) == 64 else base64.b64decode(value, validate=True)
        return decoded.hex() if len(decoded) == 32 else None
    except (ValueError, TypeError):
        return None

"""Guards the hand-maintained GameAssetTool.csproj: the old-style project lists every source explicitly,
so a forgotten <Compile Include> only shows up as a missing type in the Windows build."""
import glob
import os
import re
import unittest

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
# Separate tools that have their own build; they are not part of GameAssetTool.exe.
EXCLUDED_PREFIXES = ("source/tools/",)


def _norm(p):
    return p.replace("\\", "/")


class ProjectFileTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(os.path.join(ROOT, "GameAssetTool.csproj"), encoding="utf-8") as f:
            cls.text = f.read()

    def test_every_source_file_is_compiled(self):
        included = {_norm(i) for i in re.findall(r'<Compile Include="([^"]+)"', self.text)}
        on_disk = {_norm(os.path.relpath(f, ROOT)) for f in glob.glob(os.path.join(ROOT, "source", "**", "*.cs"), recursive=True)}
        on_disk = {f for f in on_disk if not f.startswith(EXCLUDED_PREFIXES)}
        self.assertEqual([], sorted(on_disk - included), "source files missing from GameAssetTool.csproj")

    def test_every_compile_entry_exists_once(self):
        entries = [_norm(i) for i in re.findall(r'<Compile Include="([^"]+)"', self.text)]
        self.assertEqual([], sorted({e for e in entries if entries.count(e) > 1}), "duplicate Compile entries")
        self.assertEqual([], [e for e in entries if not os.path.exists(os.path.join(ROOT, e))], "Compile entries without a file")

    def test_unconditional_embedded_resources_exist(self):
        for m in re.finditer(r'<EmbeddedResource Include="([^"]+)"([^>]*)>', self.text):
            if "Condition=" in m.group(2):
                continue
            self.assertTrue(os.path.exists(os.path.join(ROOT, _norm(m.group(1)))), m.group(1))


if __name__ == "__main__":
    unittest.main()

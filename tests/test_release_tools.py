import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "source", "scripts"))
import prepare_release as pr

CHANGELOG = "# Changelog\n\n## Unreleased\n- New thing.\n\n## 2.5.9 - 2026-12-04\n- Old thing.\n"


class ReleaseToolsTests(unittest.TestCase):
    def test_promote_adds_dated_section_and_fresh_unreleased(self):
        out = pr.promote_changelog(CHANGELOG, "2.6.0", "2027-01-01")
        self.assertIn("## Unreleased\n\n## 2.6.0 - 2027-01-01\n- New thing.", out)
        self.assertIn("## 2.5.9 - 2026-12-04", out)

    def test_promote_rejects_empty_unreleased_and_duplicates(self):
        with self.assertRaises(ValueError):
            pr.promote_changelog("# C\n\n## Unreleased\n\n## 2.5.9 - x\n- a\n", "2.6.0", "d")
        with self.assertRaises(ValueError):
            pr.promote_changelog(CHANGELOG, "2.5.9", "d")
        with self.assertRaises(ValueError):
            pr.promote_changelog("# C\n\n## 2.5.9 - x\n- a\n", "2.6.0", "d")

    def test_promote_keeps_crlf(self):
        out = pr.promote_changelog(CHANGELOG.replace("\n", "\r\n"), "2.6.0", "2027-01-01")
        self.assertNotIn("\n", out.replace("\r\n", ""))

    def test_release_notes_returns_only_that_section(self):
        self.assertEqual("- Old thing.\n", pr.release_notes(CHANGELOG, "2.5.9"))
        self.assertEqual("- New thing.\n", pr.release_notes(pr.promote_changelog(CHANGELOG, "2.6.0", "d"), "2.6.0"))
        with self.assertRaises(ValueError):
            pr.release_notes(CHANGELOG, "9.9.9")

    def test_update_readme(self):
        text = "![V](https://img.shields.io/badge/version-2.5.9-blue)\nrelease/GameAssetTool-v2.5.9.exe\n"
        out = pr.update_readme(text, "2.6.0")
        self.assertIn("version-2.6.0-blue", out)
        self.assertIn("GameAssetTool-v2.6.0.exe", out)

    def test_repository_version_files_agree(self):
        root = pr.ROOT
        version = open(os.path.join(root, "version.txt")).read().strip()
        self.assertIn("version-" + version + "-blue", open(os.path.join(root, "README.md"), encoding="utf-8").read())
        self.assertIn("## " + version, open(os.path.join(root, "CHANGELOG.md"), encoding="utf-8").read())


if __name__ == "__main__":
    unittest.main()

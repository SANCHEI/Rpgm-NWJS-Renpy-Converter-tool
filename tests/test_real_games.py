import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import real_games as rg

OLD = {"engine": "nwjs", "status": "ok", "extracted": 10, "bytes": 1000, "errors": 0, "skipped": 0}


class CompareTests(unittest.TestCase):
    def test_identical_run_has_no_problems(self):
        self.assertEqual([], rg.compare({"G": OLD}, {"G": dict(OLD)}))

    def test_more_files_is_not_a_regression(self):
        new = dict(OLD, extracted=12, bytes=1500)
        self.assertEqual([], rg.compare({"G": OLD}, {"G": new}))

    def test_regressions_are_reported(self):
        new = dict(OLD, engine="renpy", status="completed-with-errors", extracted=9, bytes=900, errors=2)
        text = " | ".join(rg.compare({"G": OLD}, {"G": new}))
        for part in ("engine nwjs -> renpy", "status ok -> completed-with-errors", "extracted 10 -> 9", "bytes 1000 -> 900", "errors 0 -> 2"):
            self.assertIn(part, text)

    def test_missing_game_is_a_problem_but_new_game_is_not(self):
        self.assertEqual(["G: missing in the new run"], rg.compare({"G": OLD}, {"H": OLD}))

    def test_game_name_handles_trailing_separators(self):
        self.assertEqual("My Game", rg.game_name("/x/My Game/"))


if __name__ == "__main__":
    unittest.main()

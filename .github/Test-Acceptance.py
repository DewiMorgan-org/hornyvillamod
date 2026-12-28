"""Exercise the exact workflow script with synthetic events and no network."""
import json
import os
import textwrap
import unittest
from pathlib import Path
from unittest.mock import mock_open, patch

workflow = Path(__file__).parent / "workflows" / "acceptance.yml"
script = textwrap.dedent(workflow.read_text(encoding="utf-8").split("run: |\n", 1)[1])
sha = "a" * 40
empty = f"- [ ] Accept after testing and review of `{sha}`"
ticked = empty.replace("[ ]", "[x]")


class Acceptance(unittest.TestCase):
    def record(self, action="edited", old=empty, new=ticked, sender=1, revision=sha):
        event = {
            "action": action,
            "changes": {"body": {"from": old}},
            "pull_request": {"head": {"sha": revision}, "number": 1, "html_url": "https://example.org/1", "body": new},
            "repository": {"owner": {"id": 1}},
            "sender": {"id": sender},
        }
        with patch.dict(os.environ, GITHUB_EVENT_PATH="event", GITHUB_REPOSITORY="example/repo"), \
                patch("builtins.open", mock_open(read_data=json.dumps(event))), \
                patch("subprocess.run") as run:
            try:
                exec(script, {})
            except SystemExit as error:
                self.assertEqual(error.code, 0)
            if not run.called:
                return None
            run.assert_called_once()
            args = run.call_args.args[0]
            self.assertIn(f"repos/example/repo/statuses/{revision}", args)
            return next(arg for arg in args if arg.startswith("state="))

    def test_owner(self):
        self.assertEqual(self.record(), "state=success")
        self.assertEqual(self.record(old=ticked, new=empty), "state=pending")

    def test_no_implicit_approval(self):
        for action in ("opened", "synchronize", "reopened"):
            self.assertEqual(self.record(action=action), "state=pending")
        self.assertEqual(self.record(sender=2), "state=pending")
        self.assertEqual(self.record(old=""), "state=pending")
        self.assertIsNone(self.record(revision="b" * 40))
        self.assertIsNone(self.record(old=ticked, new=ticked + "\nComment"))


if __name__ == "__main__":
    unittest.main()

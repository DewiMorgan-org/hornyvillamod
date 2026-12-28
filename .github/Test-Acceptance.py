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
digest = "A" * 64
empty += f"\n**DLL SHA-256** `{digest}`"
ticked = empty.replace("[ ]", "[x]")


class Acceptance(unittest.TestCase):
    def record(self, old=empty, new=ticked, editor="example", revision=sha, event_body=None):
        event = {"pull_request": {"head": {"sha": sha}, "number": 1,
                                  "html_url": "https://example.org/1", "body": event_body}}
        edits = [{"editor": {"login": editor}, "diff": new}, {"diff": old}]
        live = {"headRefOid": revision, "body": new, "userContentEdits": {"nodes": edits}}
        response = json.dumps({"data": {"repository": {"pullRequest": live}}})
        with patch.dict(os.environ, GITHUB_EVENT_PATH="event", GITHUB_REPOSITORY="example/repo"), \
                patch("builtins.open", mock_open(read_data=json.dumps(event))), \
                patch("subprocess.check_output", return_value=response), patch("subprocess.run") as run:
            try:
                exec(script, {})
            except SystemExit as error:
                self.assertEqual(error.code, 0)
            if not run.called:
                return None
            run.assert_called_once()
            args = run.call_args.args[0]
            self.assertIn(f"repos/example/repo/statuses/{revision}", args)
            if "state=success" in args:
                self.assertIn(f"description=PR #1 accepted DLL {digest}", args)
            return next(arg for arg in args if arg.startswith("state="))

    def test_live_owner_edit(self):
        self.assertEqual(self.record(), "state=success")
        self.assertEqual(self.record(new="  " + ticked, event_body=empty), "state=success")
        self.assertEqual(self.record(old=ticked, new=empty, event_body=ticked), "state=pending")
        self.assertEqual(self.record(editor="someone-else", event_body=ticked), "state=pending")
        self.assertIsNone(self.record(revision="b" * 40))

    def test_no_implicit_approval(self):
        for old in ("", ticked, empty.replace(digest, "B" * 64)):
            self.assertEqual(self.record(old=old), "state=pending")
        for new in (empty, ticked + "\n" + ticked, ticked.replace(digest, "tampered")):
            self.assertEqual(self.record(new=new), "state=pending")


if __name__ == "__main__":
    unittest.main()

import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

from enable_i18n import (
    ALARM_LOADER_MARKER,
    FOCUS_LOADER_MARKER,
    GUARD_ATTR,
    LOADER_MARKER,
    MOTIVATION_LOADER_MARKER,
)


class EnableI18nTests(unittest.TestCase):
    def test_generation_relocates_legacy_loader_and_is_byte_stable(self):
        with tempfile.TemporaryDirectory() as directory:
            index = Path(directory) / "index.html"
            index.write_bytes(
                ('<html>\r\n<head>\r\n<meta charset="UTF-8" />\r\n'
                 '<title>Michel’s Life</title>\r\n</head>\r\n<body>\r\n'
                 f'{LOADER_MARKER}\r\n<p>Preserve this content</p>\r\n'
                 '</body>\r\n</html>\r\n').encode("utf-8")
            )
            command = [
                sys.executable, str(Path(__file__).with_name("enable_i18n.py")),
                "--index", str(index),
            ]
            subprocess.run(command, check=True, capture_output=True)
            generated = index.read_bytes()
            markup = generated.decode("utf-8")
            markers = (
                LOADER_MARKER, MOTIVATION_LOADER_MARKER,
                FOCUS_LOADER_MARKER, ALARM_LOADER_MARKER,
            )
            for marker in (*markers, GUARD_ATTR):
                self.assertEqual(markup.count(marker), 1)
            self.assertLess(markup.index('charset='), markup.index(GUARD_ATTR))
            self.assertIn("\n".join((*markers, "</head>")), markup)
            self.assertIn("<p>Preserve this content</p>", markup)

            subprocess.run(command, check=True, capture_output=True)
            self.assertEqual(index.read_bytes(), generated)


if __name__ == "__main__":
    unittest.main()

import os
import unittest
from unittest.mock import patch
from download_latest_michels_life_bundle import select_bundle, request, resolve

REPO = "michels-lab/michel-s-life-releases"

def release(tag, draft=False, prerelease=False, url=None, asset=True):
    return {"tag_name": tag, "draft": draft, "prerelease": prerelease,
            "assets": [{"name": "AppBundle.zip", "browser_download_url":
                       url or f"https://github.com/{REPO}/releases/download/{tag}/AppBundle.zip"}] if asset else []}

class BootstrapTests(unittest.TestCase):
    def test_paired_beats_older_plain_and_windows_only_beats_paired(self):
        old = release("v3.0.234")
        paired = release("v3.0.235-android-v0.2.24")
        windows = release("v3.0.236")
        self.assertEqual(select_bundle([old, paired], REPO)[0], paired["tag_name"])
        self.assertEqual(select_bundle([windows, paired, old], REPO)[0], windows["tag_name"])

    def test_ignores_preview_draft_android_only_missing_and_untrusted_url(self):
        good = release("v3.0.235-android-v0.2.24")
        rejected = [release("v3.0.300", draft=True), release("v3.0.301", prerelease=True),
                    release("android-v9.0.0"), release("v3.0.400", asset=False),
                    release("v3.0.500", url="https://example.invalid/AppBundle.zip"),
                    release("v3.0.600-rc1")]
        self.assertEqual(select_bundle(rejected + [good], REPO)[0], good["tag_name"])

    def test_same_version_different_release_is_not_silently_selected(self):
        with self.assertRaisesRegex(RuntimeError, "Ambiguous"):
            select_bundle([release("v3.0.235"), release("v3.0.235-android-v0.2.24")], REPO)

    def test_no_token_to_external_or_public_download_hosts(self):
        with patch.dict(os.environ, {"GITHUB_TOKEN": "test-token"}):
            self.assertEqual(request("https://api.github.com/repos/a/b/releases").get_header("Authorization"), "Bearer test-token")
            for url in ("https://github.com/a/b/releases/download/v1/AppBundle.zip",
                        "https://api.github.com.example.invalid/", "http://api.github.com/", "https://example.invalid/"):
                self.assertIsNone(request(url).get_header("Authorization"))

    def test_bounded_pagination_selects_later_windows_asset(self):
        with patch("download_latest_michels_life_bundle._load_releases", side_effect=[
                [release("android-v9.0.0")] * 100, [release("v3.0.235-android-v0.2.24")]]) as load:
            self.assertEqual(resolve(REPO)[0], "v3.0.235-android-v0.2.24")
            self.assertEqual(load.call_count, 2)

if __name__ == "__main__":
    unittest.main()

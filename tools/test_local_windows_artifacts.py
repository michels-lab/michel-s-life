import json
import struct
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import zipfile

import local_windows_artifacts as local


def synthetic_pe(machine=0x8664):
    # Structural fixture only; never execute or claim this is a real binary.
    data = bytearray(512)
    data[:2] = b"MZ"
    struct.pack_into("<I", data, 60, 64)
    data[64:68] = bytes((0x50, 0x45, 0, 0))
    struct.pack_into("<HH", data, 68, machine, 1)
    struct.pack_into("<H", data, 84, 112)
    struct.pack_into("<H", data, 88, 0x20b if machine == 0x8664 else 0x10b)
    return bytes(data)


class LocalWindowsArtifactsTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.bundle = self.root / "AppBundle.zip"
        self.receipt = self.root / "receipt.json"
        self.receipt.write_text(json.dumps({"tag": "v3.0.235-android-v0.2.24"}))
        self.files = {}
        for name in local.MODULES:
            self.files[name] = self.root / "src/MichelsLife/frontend" / name
        for name in local.BRAND:
            self.files["assets/" + name] = self.root / "branding" / name
        for name, source in self.files.items():
            source.parent.mkdir(parents=True, exist_ok=True)
            source.write_bytes(name.encode())
        self.files["index.html"].write_text("const VERSION='3.0.235'\nwindow.__MICHELS_LIFE_BUILD__='3.0.235'\nshell.dataset.v30171Canonical='3.0.235';", encoding="utf-8")
        with zipfile.ZipFile(self.bundle, "w") as archive:
            for name, source in self.files.items():
                archive.write(source, name)
        self.portable = self.root / "portable.exe"
        self.setup = self.root / "setup.exe"
        self.icon = self.root / "icon.ico"
        self.portable.write_bytes(synthetic_pe())
        self.setup.write_bytes(synthetic_pe(0x14c))
        self.icon.write_bytes(b"icon")
        self.out = self.root / "out"

    def release(self):
        tag = "v3.0.235-android-v0.2.24"
        return {"tag_name": tag, "draft": False, "prerelease": False,
                "assets": [{"name": "AppBundle.zip", "size": 1234,
                            "browser_download_url": local.BASE + tag + "/AppBundle.zip"}]}

    def emit(self):
        return local.publish(self.out, "3.0.235", "a"*40, "dirty", self.root,
                             self.portable, self.setup, self.bundle, self.icon, self.receipt)

    def test_unified_tag(self):
        self.assertEqual(local.select_asset(self.release())["tag"], "v3.0.235-android-v0.2.24")

    def test_prerelease_and_wrong_origin(self):
        for field in ("draft", "prerelease"):
            r = self.release()
            r[field] = True
            with self.assertRaises(ValueError):
                local.select_asset(r)
        r = self.release()
        r["assets"][0]["browser_download_url"] = "https://example.com/AppBundle.zip"
        with self.assertRaises(ValueError):
            local.select_asset(r)

    def test_duplicate_asset_and_invalid_digest(self):
        r = self.release()
        r["assets"] *= 2
        with self.assertRaises(ValueError):
            local.select_asset(r)
        r = self.release()
        r["assets"][0]["digest"] = "sha256:bad"
        with self.assertRaises(ValueError):
            local.select_asset(r)

    def test_explicit_untrusted_url_rejected_before_network(self):
        with patch.object(local.urllib.request, "urlopen") as open_url:
            with self.assertRaises(ValueError):
                local.bootstrap(self.bundle, self.receipt, "https://example.com/file.zip")
            open_url.assert_not_called()

    def test_semantic_selection_and_ambiguity(self):
        latest = self.release()
        older = self.release()
        older["tag_name"] = "v3.0.99"
        older["assets"][0]["browser_download_url"] = local.BASE + "v3.0.99/AppBundle.zip"
        android_only = {"tag_name": "v9.0.0-android-v2.0.0", "draft": False,
                        "prerelease": False, "assets": []}
        self.assertEqual(local.select_newest([older, android_only, latest])["tag"], latest["tag_name"])
        with self.assertRaises(ValueError):
            local.select_newest([latest, latest])

    def test_bootstrap_size_mismatch_preserves_old_bundle(self):
        old = self.bundle.read_bytes()
        release = self.release()
        def fake_download(url, path):
            path.write_bytes(b"wrong-size")
        with patch.object(local, "metadata", return_value=[release]), \
             patch.object(local, "download", side_effect=fake_download), \
             patch.dict(local.os.environ):
            with self.assertRaisesRegex(ValueError, "byte count"):
                local.bootstrap(self.bundle, self.receipt)
        self.assertEqual(old, self.bundle.read_bytes())

    def test_bootstrap_digest_mismatch_preserves_old_bundle(self):
        old = self.bundle.read_bytes()
        release = self.release()
        release["assets"][0]["digest"] = "sha256:" + "0"*64
        def fake_download(url, path):
            path.write_bytes(b"x"*1234)
        with patch.object(local, "metadata", return_value=[release]), \
             patch.object(local, "download", side_effect=fake_download), \
             patch.dict(local.os.environ):
            with self.assertRaisesRegex(ValueError, "digest mismatch"):
                local.bootstrap(self.bundle, self.receipt)
        self.assertEqual(old, self.bundle.read_bytes())

    def test_stale_bundle_rejected(self):
        self.files["i18n.js"].write_text("new")
        with self.assertRaises(ValueError):
            self.emit()
        self.assertFalse(self.out.exists())

    def test_duplicate_bundle_entry_rejected(self):
        with zipfile.ZipFile(self.bundle, "a") as archive:
            archive.writestr("i18n.js", b"i18n.js")
        with self.assertRaises(ValueError):
            self.emit()

    def test_non_exe_rejected(self):
        self.setup.write_bytes(b"error page")
        with self.assertRaises(ValueError):
            self.emit()
        self.assertFalse(self.out.exists())

    def test_mz_only_rejected(self):
        self.portable.write_bytes(b"MZ" + b"x" * 510)
        with self.assertRaisesRegex(ValueError, "PE header offset"):
            self.emit()
        self.assertFalse(self.out.exists())

    def test_real_pe_magic_and_offsets(self):
        data = synthetic_pe()
        self.assertEqual(len(data),512)
        self.assertEqual(data[64:68].hex(),"50450000")
        self.assertEqual(struct.unpack_from("<H",data,68)[0],0x8664)
        local.verify_pe(self.portable,"MichelsLife-Portable-v3.0.235.exe")
        # Reject the original mistakenly escaped signature as well as a
        # truncated optional header; do not weaken the executable validator.
        damaged=bytearray(data)
        damaged[64:68]=bytes((0x50,0x45,0x5c,0x30))
        self.portable.write_bytes(damaged)
        with self.assertRaisesRegex(ValueError,"Invalid PE header"):
            self.emit()
        self.portable.write_bytes(data[:89])
        with self.assertRaises(ValueError): self.emit()

    def test_wrong_portable_architecture_rejected(self):
        self.portable.write_bytes(synthetic_pe(0x14c))
        with self.assertRaisesRegex(ValueError, "must be x64"):
            self.emit()

    def test_matching_source_and_bundle_wrong_version_rejected(self):
        source = self.files["index.html"]
        source.write_text(source.read_text().replace("3.0.235", "3.0.234"))
        with zipfile.ZipFile(self.bundle, "w") as archive:
            for name, source in self.files.items():
                archive.write(source, name)
        with self.assertRaisesRegex(ValueError, "Frontend version"):
            self.emit()
        self.assertFalse(self.out.exists())

    def test_atomic_export_hashes_and_no_overwrite(self):
        manifest = self.emit()
        self.assertFalse(manifest["installed_runtime_verified"])
        self.assertEqual(manifest["source_state_before_copy"], "dirty")
        for name, proof in manifest["artifacts"].items():
            self.assertEqual(local.digest(self.out / name), proof["sha256"])
            self.assertTrue((self.out / (name + ".sha256")).is_file())
        before = (self.out / "BUILD_INFO.json").read_bytes()
        with self.assertRaises(FileExistsError):
            self.emit()
        self.assertEqual(before, (self.out / "BUILD_INFO.json").read_bytes())

    def test_interrupted_copy_never_publishes(self):
        real = local.shutil.copyfile
        def fail(src, dst):
            if Path(src) == self.setup:
                raise OSError("simulated disk failure")
            return real(src, dst)
        with patch.object(local.shutil, "copyfile", side_effect=fail):
            with self.assertRaises(OSError):
                self.emit()
        self.assertFalse(self.out.exists())
        self.assertFalse(list(self.root.glob(".ml-build-*")))


if __name__ == "__main__":
    unittest.main()

#!/usr/bin/env python3
"""Adapted #247 diagnostics for the inset-aware consolidated driver."""
import json
import os
from pathlib import Path
import random
import struct
import subprocess
import tempfile
import unittest
from unittest.mock import patch
import zlib
import native_onboarding_touch as native

def png_fixture(width=360,height=800):
    pixels=random.Random(2026).randbytes(width*height*4)
    raw=b"".join(b"\0"+pixels[y*width*4:(y+1)*width*4] for y in range(height))
    def chunk(kind,payload):
        body=kind+payload
        return struct.pack(">I",len(payload))+body+struct.pack(">I",zlib.crc32(body)&0xffffffff)
    return (bytes.fromhex("89504e470d0a1a0a")+
      chunk(b"IHDR",struct.pack(">IIBBBBB",width,height,8,6,0,0,0))+
      chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))

class NativeOnboardingFailureEvidenceTests(unittest.TestCase):
    def fixture(self):
        return {"step":2,"action":"next","viewport":{"width":360,"height":760},
                "button":{"width":92,"height":48},"points":[{"x":288,"y":608,"topmost":True}]}
    def capture(self, output, report):
        native.capture_failure_evidence(output,native.SERIAL,self.fixture(),(360,800),(0,20,360,780),report)
    def test_failed_real_tap_saves_inset_geometry_valid_png_and_sanitized_anr(self):
        report={"completed":False,"attempts":[{"x":288,"y":628,"after":2}]}
        with tempfile.TemporaryDirectory() as tmp, \
             patch.dict(os.environ,{"GITHUB_ACTIONS":"true"}), \
             patch("subprocess.run",return_value=subprocess.CompletedProcess([],0,stdout=png_fixture(),stderr=b"")) as shot, \
             patch.object(native,"adb",side_effect=["emulator-5554 device\n","ANR in com.google.android.apps.nexuslauncher"]):
            path=Path(tmp)/"touch.json"
            self.capture(path,report)
            self.assertFalse(report["completed"])
            self.assertEqual(report["points"][0]["nativeY"],628)
            self.assertEqual(report["webViewBounds"],[0,20,360,780])
            self.assertTrue(report["failureEvidence"]["nativeScreenshotSaved"])
            self.assertTrue(report["failureEvidence"]["pixelLauncherAnrInLastAnr"])
            self.assertTrue((Path(tmp)/"touch-native-failure.png").exists())
            self.assertNotIn("ANR in",json.dumps(report))
            self.assertEqual(shot.call_args.args[0][:3],["adb","-s",native.SERIAL])
    def test_invalid_or_wrong_size_png_is_not_claimed(self):
        for pixels in (b"\x89PNG\r\n\x1a\n"+b"x"*30001,png_fixture(400,800)):
            with tempfile.TemporaryDirectory() as tmp, \
                 patch.dict(os.environ,{"GITHUB_ACTIONS":"true"}), \
                 patch("subprocess.run",return_value=subprocess.CompletedProcess([],0,stdout=pixels,stderr=b"")), \
                 patch.object(native,"adb",return_value="emulator-5554 device\n"):
                report={"completed":False}
                self.capture(Path(tmp)/"touch.json",report)
                self.assertFalse(report["failureEvidence"]["nativeScreenshotSaved"])
                self.assertFalse((Path(tmp)/"touch-native-failure.png").exists())
    def test_manual_or_shared_host_does_not_capture_screen_or_anr(self):
        for hosted,inventory in (("false","emulator-5554 device"),("true","emulator-5554 device\nother device")):
            with tempfile.TemporaryDirectory() as tmp, \
                 patch.dict(os.environ,{"GITHUB_ACTIONS":hosted}), \
                 patch("subprocess.run") as shot,patch.object(native,"adb",return_value=inventory) as adb:
                report={"completed":False}
                self.capture(Path(tmp)/"touch.json",report)
                shot.assert_not_called()
                self.assertFalse(report["failureEvidence"]["nativeScreenshotSaved"])
                self.assertEqual(adb.call_count,1 if hosted=="true" else 0)
if __name__=="__main__":
    unittest.main()

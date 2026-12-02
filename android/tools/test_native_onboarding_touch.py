#!/usr/bin/env python3
"""Regression fixtures for failed native onboarding tap evidence."""
import json
from pathlib import Path
import random
import struct
import subprocess
import tempfile
import unittest
from unittest.mock import patch
import zlib

import native_onboarding_touch as native


def png_fixture():
    width,height=120,100
    pixels=random.Random(2026).randbytes(width*height*4)
    raw=b"".join(b"\0"+pixels[y*width*4:(y+1)*width*4] for y in range(height))
    def chunk(kind,payload):
        body=kind+payload
        return struct.pack(">I",len(payload))+body+struct.pack(">I",zlib.crc32(body)&0xffffffff)
    return (bytes.fromhex("89504e470d0a1a0a")+
      chunk(b"IHDR",struct.pack(">IIBBBBB",width,height,8,6,0,0,0))+
      chunk(b"IDAT",zlib.compress(raw))+chunk(b"IEND",b""))


class NativeOnboardingFailureEvidenceTests(unittest.TestCase):
    def test_failed_real_tap_saves_geometry_valid_png_and_sanitized_launcher_anr(self):
        fixture=png_fixture()
        self.assertGreater(len(fixture),30000)
        self.assertTrue(native.valid_png(fixture))
        with patch("subprocess.run",return_value=subprocess.CompletedProcess([],0,stdout=fixture,stderr=b"")), \
             patch.object(native,"adb",return_value="ANR in com.google.android.apps.nexuslauncher"):
            with tempfile.TemporaryDirectory() as tmp:
                report=Path(tmp)/"touch.json"
                native.capture_failure_evidence(str(report),{
                    "step":2,"action":"next","viewport":{"width":393,"height":873},
                    "button":{"width":92,"height":48},
                    "points":[{"x":300,"y":700,"topmost":True}]},
                    (1080,2400),[{"x":824,"y":1924,"after":2}])
                evidence=json.loads(report.read_text(encoding="utf-8"))
                self.assertFalse(evidence["completed"])
                self.assertEqual(evidence["webViewViewport"],{"width":393,"height":873})
                self.assertEqual(evidence["points"][0]["nativeX"],824)
                self.assertTrue(evidence["failureEvidence"]["nativeScreenshotSaved"])
                self.assertTrue(evidence["failureEvidence"]["pixelLauncherAnrInLastAnr"])
                self.assertTrue(native.valid_png((Path(tmp)/"touch-native-failure.png").read_bytes()))
                self.assertNotIn("ANR in",report.read_text(encoding="utf-8"),
                                 "raw last-ANR diagnostics must not be copied into evidence")

    def test_invalid_screenshot_is_not_claimed_as_failure_pixels(self):
        with patch("subprocess.run",return_value=subprocess.CompletedProcess([],0,
              stdout=bytes.fromhex("89504e470d0a1a0a")+b"x"*30001,stderr=b"")), \
             patch.object(native,"adb",return_value=""):
            with tempfile.TemporaryDirectory() as tmp:
                report=Path(tmp)/"touch.json"
                native.capture_failure_evidence(str(report),{
                    "step":1,"action":"next","viewport":{"width":393,"height":873},
                    "button":{"width":92,"height":48},"points":[]},
                    (1080,2400),[])
                evidence=json.loads(report.read_text(encoding="utf-8"))
                self.assertFalse(evidence["failureEvidence"]["nativeScreenshotSaved"])
                self.assertFalse((Path(tmp)/"touch-native-failure.png").exists())

    def test_real_native_mapping_rejects_out_of_range_points(self):
        viewport={"width":393,"height":873}
        self.assertEqual(native.map_native_point({"x":100,"y":700},(1080,2400),viewport),(275,1924))
        self.assertIsNone(native.map_native_point({"x":-1,"y":700},(1080,2400),viewport))
        self.assertIsNone(native.map_native_point({"x":100,"y":700},(1080,2400),{"width":0,"height":873}))


if __name__=="__main__":
    unittest.main()

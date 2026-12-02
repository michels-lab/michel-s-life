#!/usr/bin/env python3
"""Keep native candidate emulator profile experiments explicit and fail closed."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
WORKFLOW = (ROOT / ".github/workflows/android-build.yml").read_text(encoding="utf-8")
SMOKE = (ROOT / "android/tools/smoke_candidate_apk_install.sh").read_text(encoding="utf-8")


def job(name: str, next_job: str) -> str:
    start = WORKFLOW.index(f"  {name}:\n")
    end = WORKFLOW.index(f"  {next_job}:\n", start)
    return WORKFLOW[start:end]


class CandidateEmulatorProfileTests(unittest.TestCase):
    def test_android14_and_16_reuse_the_profile_that_passed_on_android15(self):
        api16 = job("installed-candidate-smoke", "installed-candidate-android15-smoke")
        api15 = job("installed-candidate-android15-smoke", "installed-candidate-android14-smoke")
        api14 = WORKFLOW.split("  installed-candidate-android14-smoke:\n", 1)[1]
        for profile in (api14, api15, api16):
            with self.subTest(api=profile.splitlines()[2].strip()):
                self.assertIn("-gpu software", profile)
                self.assertNotIn("-gpu swiftshader_indirect", profile)
                self.assertNotIn("-gpu swiftshader ", profile)
                self.assertIn("script: bash android/tools/smoke_candidate_apk_install.sh", profile)

    def test_failing_emulator_profiles_are_negative_regressions(self):
        # These configurations produced a native QEMU/ADB disappearance on the
        # exact candidate; they must not silently return as the candidate profile.
        failed_profiles = ("-gpu swiftshader -feature -Vulkan", "-gpu swiftshader_indirect -feature -Vulkan")
        api16 = job("installed-candidate-smoke", "installed-candidate-android15-smoke")
        api14 = WORKFLOW.split("  installed-candidate-android14-smoke:\n", 1)[1]
        for failed in failed_profiles:
            self.assertNotIn(failed, api16 + api14)

    def test_native_evidence_gates_are_not_relaxed(self):
        for required in (
            'MLV_REQUIRE_NATIVE_STATE_PROBE: "1"',
            "Native Android pixels present",
            "native-canonical-persistence-comparison.json",
            "native-canonical-second-relaunch-comparison.json",
            "native-canonical-consecutive-relaunch-comparison.json",
            "if [[ \"$NATIVE_STATE_TEST\" -eq 1 ]]; then",
        ):
            self.assertIn(required, WORKFLOW + SMOKE)
        self.assertIn("Missing real native Android pixels after five screenshot attempts", SMOKE)
        self.assertIn("set -euo pipefail", SMOKE)


if __name__ == "__main__":
    unittest.main()

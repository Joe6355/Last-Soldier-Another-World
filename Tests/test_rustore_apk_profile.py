"""Exercise the RuStore profile check in memory, without loading player saves or an Android SDK."""
from io import BytesIO
from pathlib import Path
from runpy import run_path
from unittest import TestCase, main
from zipfile import ZipFile


verifier = run_path(str(Path(__file__).resolve().parents[1] / "Tools" / "Verify-RuStoreApk.py"))
base = b"\xaf\x1b\xb1\xfa\x1f\x00\x00\x00RuStoreMenu\x00GameProgress\x00PlayerController\x00"
winter = b"OpenQaAdmin\x00QaAdmin\x00QaLaunch\x00QaLineup\x00QaCoins\x00QaWave\x00QaStart\x00"
camp = b"CampHomestead\x00CabbageMarket\x00RuStore.Homestead.v1\x00"
controls = (b"OpenQaCamp\x00QaSetClock\x00QaSetLight\x00QaSkill\x00QaGive\x00QaSupply\x00"
            b"QaReturnToClock\x00QaLight\x00QaApplyClock\x00RuStore.Homestead.QA.v1\x00")


def profile(data):
    with ZipFile(BytesIO(), "w") as archive:
        if data is not None:
            archive.writestr("assets/bin/Data/Managed/Metadata/global-metadata.dat", data)
        return verifier["player_profile"](archive)["detected"]


class PlayerProfileTests(TestCase):
    def test_old_and_current_players(self):
        for extra in (b"", camp):
            self.assertEqual(profile(base + extra), "release")
        self.assertEqual(profile(base + winter), "qa")
        self.assertEqual(profile(base + camp + winter + controls), "qa")

    def test_missing_or_unrecognized_player(self):
        for data in (None, b"", b"RuStoreMenu", base[:8], base[8:]):
            self.assertEqual(profile(data), "unknown")

    def test_ambiguous_metadata(self):
        with ZipFile(BytesIO(), "w") as archive:
            archive.writestr(verifier["METADATA"], base + winter)
            with self.assertWarns(UserWarning):
                archive.writestr(verifier["METADATA"], base)
            self.assertEqual(verifier["player_profile"](archive)["detected"], "unknown")

    def test_partial_admin(self):
        for extra in (b"QaAdmin", b"QaLaunch", camp + winter, camp + controls,
                      winter + controls, camp + winter + controls.replace(b"QaSetClock", b"")):
            with self.subTest(extra=extra):
                self.assertEqual(profile(base + extra), "unexpected")

    def test_editor_code_rejected_in_both_players(self):
        for marker in (b"TestClock", b"SaveForTests", b"BlockRouteForTests", b"HomesteadChecks"):
            for extra in (b"", winter + controls):
                self.assertEqual(profile(base + camp + extra + marker), "unexpected")


if __name__ == "__main__":
    main()

import unittest

from source_check import check_storage_identity, check_language, EMAIL, SENSITIVE, check_meta, check_path, check_versions


class RejectionTests(unittest.TestCase):
    def test_english_materials(self):
        for name in ("README.md", "Installer/Setup.cs", "Distribution/Launch-LAN.cmd",
                     "LunarArena/Assets/Scripts/UI/Menu.cs"):
            with self.assertRaises(ValueError):
                check_language(name, "V\u00fdb\u011br slo\u017eky")
        with self.assertRaises(ValueError):
            check_language("Docs/PLAYING.md", "Spus" + "tit")
        check_language("LunarArena/Assets/Scripts/UI/Menu.cs", 'LocalText("Hr\u00e1\u010d", "Player")')

    def test_paths(self):
        for name in ("../bad", "LunarArena/Library/a", "a/.env.local", "file.pfx", "game.exe",
                     "Promo/UI/test.png", "START.txt", "Distribution/START.txt", "compile-test.ps1"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                check_path(name)
        check_path(".env.example")

    def test_root_directory_names(self):
        for name in ("Docs/PLAYING.md", "AudioTools/build.py", ".github/workflows/source.yml"):
            check_path(name)
        for name in ("docs/PLAYING.md", "audio-tools/build.py", ".GitHub/workflows/source.yml"):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "Invalid root folder"):
                check_path(name)

    def test_sensitive_examples(self):
        for data in (b"ghp_" + b"x" * 36, b"C:" + b"/Users/" + b"name/profile"):
            self.assertIsNotNone(SENSITIVE.search(data))
        self.assertIsNotNone(EMAIL.search(b"test" + b"@example.invalid"))

    def test_missing_meta(self):
        with self.assertRaisesRegex(ValueError, "Missing metadata"):
            check_meta({"LunarArena/Assets/A.cs"}, lambda _: b"")

    def test_guid_collision(self):
        names = {"LunarArena/Assets/" + file + ext for file in ("A", "B")
                 for ext in (".cs", ".cs.meta")}
        with self.assertRaisesRegex(ValueError, "Duplicate GUID"):
            check_meta(names, lambda _: b"guid: " + b"a" * 32)

    def test_storage_identity(self):
        settings = "  companyName: Lunar Arena Project\n  productName: Lunar Arena\n"
        check_storage_identity(settings)
        for invalid in (settings.replace("Project", "Test"), settings.replace("productName", "other"),
                        settings + "  productName: Another game\n"):
            with self.assertRaisesRegex(ValueError, "storage identity"):
                check_storage_identity(invalid)

    def test_public_version(self):
        title = "# Lunar Arena 1.0.0"
        self.assertEqual(check_versions("  bundleVersion: 1.0.0", title, "## 1.0.0"), "1.0.0")
        for invalid in ("", "bundleVersion: 1.0", "bundleVersion: 1.0.0/extra",
                        "bundleVersion: 1.0.0\nbundleVersion: 1.0.0"):
            with self.assertRaisesRegex(ValueError, "Unity version"):
                check_versions(invalid, title, "## 1.0.0")

    def test_release_title(self):
        title = "# Lunar Arena 1.0.0"
        notes = "## 1.0.0 – Initial Public Release\n\n- Local and LAN battles\n"
        self.assertEqual(check_versions("bundleVersion: 1.0.0", title, notes), "1.0.0")
        with self.assertRaisesRegex(ValueError, "CHANGELOG"):
            check_versions("bundleVersion: 1.0.0", title, notes + "\n## 1.0.0")

    def test_release_mismatch(self):
        with self.assertRaisesRegex(ValueError, "CHANGELOG"):
            check_versions("bundleVersion: 99.0.0", "# Lunar Arena 99.0.0", "## 98.0.0")


if __name__ == "__main__":
    unittest.main()

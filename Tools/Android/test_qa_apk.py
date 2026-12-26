"""Exercise the QA package boundary with a reviewed development APK, never a device."""
import argparse
import sys
import unittest
from pathlib import Path
from zipfile import ZipFile

import prepare_qa_apk as qa


def setUpModule():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, required=True)
    parser.add_argument("--sha256", required=True)
    args = parser.parse_args()
    if qa.sha256(args.input) != args.sha256.lower():
        raise ValueError("Fixture digest changed")
    with ZipFile(args.input) as archive:
        PackageTests.xml = archive.read(qa.MANIFEST)
        PackageTests.table = archive.read(qa.RESOURCES)
        PackageTests.entries = list(qa.payloads(archive))


class PackageTests(unittest.TestCase):
    def test_only_qa_identity_and_version_change(self):
        self.assertEqual(qa.QA_PACKAGE, "com.personal.universalgacha.qa")
        new, initial = qa.manifest(self.xml, qa.PACKAGE, qa.QA_PACKAGE, 123)
        self.assertNotEqual(new, self.xml)
        for suffix in ("", qa.AUTHORITY, qa.PRIVATE_PERMISSION):
            self.assertIn((qa.QA_PACKAGE + suffix + "\0").encode("utf-16le"), new)
            self.assertNotIn((qa.PACKAGE + suffix + "\0").encode("utf-16le"), new)
        self.assertIn("com.unity3d.player.UnityPlayerGameActivity".encode("utf-16le"), new)
        self.assertEqual(qa.manifest(new, qa.QA_PACKAGE, qa.PACKAGE, initial), (self.xml, 123))

    def test_resource_ids_are_preserved(self):
        table = qa.resource_table(self.table, qa.PACKAGE, qa.QA_PACKAGE)
        self.assertEqual(len(table), len(self.table))
        self.assertIn((qa.QA_PACKAGE + "\0").encode("utf-16le"), table)
        self.assertEqual(qa.resource_table(table, qa.QA_PACKAGE, qa.PACKAGE), self.table)

    def test_reject_other_identity_and_double_conversion(self):
        converted, _ = qa.manifest(self.xml, qa.PACKAGE, qa.QA_PACKAGE, 42)
        for xml, package in [(self.xml, "com.example.other"), (converted, qa.PACKAGE)]:
            with self.subTest(package=package), self.assertRaises(ValueError):
                qa.manifest(xml, package, qa.QA_PACKAGE, 43)
        with self.assertRaises(ValueError):
            qa.resource_table(self.table, "com.example.other", qa.QA_PACKAGE)

    def test_unexpected_private_permission_or_provider_blocks_conversion(self):
        for name in (qa.PRIVATE_PERMISSION, qa.AUTHORITY):
            before = (qa.PACKAGE + name).encode("utf-16le")
            invalid = self.xml.replace(before, ("X" + qa.PACKAGE[1:] + name).encode("utf-16le"))
            self.assertNotEqual(invalid, self.xml)
            with self.subTest(name=name), self.assertRaises(ValueError):
                qa.manifest(invalid, qa.PACKAGE, qa.QA_PACKAGE, 7)

    def test_signature_files_do_not_survive_repackaging(self):
        self.assertIn("classes.dex", self.entries)
        self.assertTrue(any(x.endswith("/libil2cpp.so") for x in self.entries))
        self.assertNotIn("META-INF/MANIFEST.MF", self.entries)
        self.assertTrue(qa.SIGNATURE.fullmatch("META-INF/DEBUG.RSA"))
        self.assertFalse(qa.SIGNATURE.fullmatch("META-INF/androidx.core_core.version"))


if __name__ == "__main__":
    unittest.main(argv=[sys.argv[0]], verbosity=2)

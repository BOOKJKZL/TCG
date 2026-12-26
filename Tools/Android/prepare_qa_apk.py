"""Create an unsigned QA APK from a hash-pinned, managed Unity development build.

Only the AAPT2 binary layout used by this game's APKs is accepted. Keep the
resource IDs, string indexes, Java namespaces and Unity payloads unchanged.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import tempfile
from zipfile import BadZipFile, ZIP_DEFLATED, ZIP_STORED, ZipFile, ZipInfo


GAME = "universal-gacha-simulator"
PACKAGE = "com.personal.universalgacha"
QA_PACKAGE = PACKAGE + ".qa"
PRIVATE_PERMISSION = ".DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"
AUTHORITY = ".androidx-startup"
MANIFEST = "AndroidManifest.xml"
RESOURCES = "resources.arsc"
BOOT = "assets/bin/Data/boot.config"
ANDROID = "http://schemas.android.com/apk/res/android"
NONE = 0xFFFFFFFF
SIGNATURE = re.compile(r"META-INF/(?:MANIFEST\.MF|[^/]+\.(?:SF|RSA|DSA|EC)|SIG-[^/]+)", re.I)


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def sha256(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def chunks(blob, expected_type, header_size):
    # ResChunk_header. Reject truncated or overlapping chunks before any edits.
    require(struct.unpack_from("<HHI", blob) == (expected_type, header_size, len(blob)),
            "Unexpected Android resource header")
    pos = header_size
    while pos < len(blob):
        kind, header, size = struct.unpack_from("<HHI", blob, pos)
        require(8 <= header <= size <= len(blob) - pos and size % 4 == 0,
                "Invalid Android chunk size")
        yield kind, header, pos, size
        pos += size


def resource_table(blob: bytes, source: str, target: str) -> bytes:
    # ResTable_package.name is a fixed char16_t[128]. Nothing else moves.
    packages = [(h, p) for kind, h, p, _ in chunks(blob, 2, 12) if kind == 0x0200]
    require(len(packages) == 1 and struct.unpack_from("<I", blob, 8)[0] == 1,
            "Expected a single application resource package")
    header, pos = packages[0]
    require(header >= 284 and struct.unpack_from("<I", blob, pos + 8)[0] == 0x7F,
            "Unexpected resource package ID")
    start = pos + 12
    require(blob[start:start + 256] == source.encode("utf-16le").ljust(256, b"\0"),
            "Unexpected resources.arsc package")
    return blob[:start] + target.encode("utf-16le").ljust(256, b"\0") + blob[start + 256:]


def manifest(blob: bytes, source: str, target: str, version: int) -> tuple[bytes, int]:
    """Edit exact typed attributes in compiled XML and rebuild its UTF-16 pool."""
    parts = list(chunks(blob, 3, 8))
    kind, pool_header, pool, size = parts[0]
    count, styles, flags, start, style_start = struct.unpack_from("<5I", blob, pool + 8)
    require((kind, pool_header, styles, flags, start, style_start) == (1, 28, 0, 0, 28 + 4 * count, 0)
            and start <= size, "Expected the unstyled UTF-16 AAPT2 XML string pool")
    strings = []
    cursor = start
    for i in range(count):
        # A string offset is relative to stringsStart, not the start of the chunk.
        offset = start + struct.unpack_from("<I", blob, pool + pool_header + 4 * i)[0]
        require(offset == cursor, "Non-contiguous manifest strings")
        length = struct.unpack_from("<H", blob, pool + offset)[0]
        cursor += 4 + 2 * length
        end = pool + cursor - 2
        require(length < 0x8000 and cursor <= size and blob[end:end + 2] == b"\0\0",
                "Invalid manifest string")
        strings.append(blob[pool + offset + 2:end].decode("utf-16le"))
    require(size - cursor < 4 and not any(blob[pool + cursor:pool + size]), "Unexpected pool padding")

    # AAPT2 stores Android attribute IDs in the resource map, indexed by name.
    kind, header, pos, length = parts[1]
    require((kind, header) == (0x0180, 8), "Missing XML resource map")
    ids = struct.unpack_from(f"<{(length - header) // 4}I", blob, pos + header)
    names = {"name": 0x01010003, "debuggable": 0x0101000F, "authorities": 0x01010018,
             "versionCode": 0x0101021B}
    expected = {
        ("manifest", "package"): "",
        ("permission", "name"): PRIVATE_PERMISSION,
        ("uses-permission", "name"): PRIVATE_PERMISSION,
        ("provider", "authorities"): AUTHORITY,
    }
    found = Counter()
    edits = {}
    data = bytearray(blob)
    old_version = None
    for kind, header, pos, length in parts[2:]:
        if kind != 0x0102:  # RES_XML_START_ELEMENT_TYPE
            require(kind in (0x0100, 0x0101, 0x0103), "Unsupported XML node")
            continue
        ext = pos + header
        ns, tag_id, first, stride, total = struct.unpack_from("<IIHHH", blob, ext)
        require(header == 16 and ns == NONE and first == stride == 20
                and header + first + total * stride == length, "Unexpected XML element layout")
        tag = strings[tag_id]
        for index in range(total):
            attr = ext + first + index * stride
            uri, key, raw, width, zero, typ, value = struct.unpack_from("<IIIHBBI", blob, attr)
            require((width, zero) == (8, 0), "Unexpected XML attribute layout")
            name = strings[key]
            field = tag, name
            if name in names:
                require(uri != NONE and strings[uri] == ANDROID and ids[key] == names[name],
                        f"Unexpected android:{name} identifier")
            if field == ("manifest", "versionCode"):
                require(typ == 0x10 and raw == NONE and old_version is None,
                        "Expected one integer versionCode")
                old_version = value
                struct.pack_into("<I", data, attr + 16, version)
            elif field == ("manifest", "versionCodeMajor"):
                raise ValueError("Unsupported long version code")
            elif field == ("application", "debuggable"):
                require(typ == 0x12 and value == NONE, "Refusing a non-debuggable build")
                found[field] += 1
            elif field in expected:
                require(typ == 3 and raw in (NONE, value), "Expected literal app identifiers")
                text = strings[value]
                if tag == "uses-permission" and text.startswith("android.permission."):
                    continue
                require(text == source + expected[field] and (name != "package" or uri == NONE),
                        f"Unexpected {tag} {name}")
                edits[value] = target + expected[field]
                found[field] += 1
            elif typ == 3:
                text = strings[value]
                if field == ("provider", "name"):
                    require(text == "androidx.startup.InitializationProvider", "Unknown provider")
                    found[field] += 1
                if field == ("meta-data", "name") and text == "unityplayer.UnityActivity":
                    found[field] += 1
                require(text not in (source, source + PRIVATE_PERMISSION, source + AUTHORITY),
                        "App identity is shared with an unexpected manifest field")
                if name == "name" and tag in ("activity", "service", "receiver", "application"):
                    require("." in text and not text.startswith("."), "Relative Java component name")

    require(found == Counter([*expected, ("application", "debuggable"), ("provider", "name"),
                              ("meta-data", "name")]) and old_version is not None,
            "Missing or ambiguous game, debug or package fields")
    replacement = bytearray(blob[pool:pool + start])
    for i, text in enumerate(strings):
        struct.pack_into("<I", replacement, pool_header + 4 * i, len(replacement) - start)
        encoded = edits.get(i, text).encode("utf-16le")
        replacement.extend(struct.pack("<H", len(encoded) // 2) + encoded + b"\0\0")
    replacement.extend(b"\0" * (-len(replacement) % 4))
    struct.pack_into("<I", replacement, 4, len(replacement))
    data[pool:pool + size] = replacement
    struct.pack_into("<I", data, 4, len(data))
    return bytes(data), old_version


def payloads(archive):
    names = archive.namelist()
    require(len(set(names)) == len(names) and all(
        not n.startswith("/") and "\\" not in n and ".." not in n.split("/") for n in names),
        "Duplicate or invalid APK entry")
    return {entry.filename: entry for entry in archive.infolist() if not SIGNATURE.fullmatch(entry.filename)}


def rebuild(source, dest, version, check_stop):
    proof = {}
    with ZipFile(source) as original:
        entries = payloads(original)
        require({"classes.dex", MANIFEST, RESOURCES, BOOT} <= entries.keys()
                and any(name.endswith("/libil2cpp.so") for name in entries)
                and any(name.endswith("/libunity.so") for name in entries),
                "Missing Unity development payload")
        require(entries[RESOURCES].compress_type == ZIP_STORED, "Compressed resource table")
        for line in original.read(BOOT).splitlines():
            if line.startswith(b"player-connection-project-name="):
                require(line == b"player-connection-project-name=StudioGachaQA", "Wrong Unity project")
        xml, old_version = manifest(original.read(MANIFEST), PACKAGE, QA_PACKAGE, version)
        table = resource_table(original.read(RESOURCES), PACKAGE, QA_PACKAGE)
        require(manifest(xml, QA_PACKAGE, PACKAGE, old_version) == (original.read(MANIFEST), version)
                and resource_table(table, QA_PACKAGE, PACKAGE) == original.read(RESOURCES),
                "QA identity edit failed its round-trip check")
        changed = {MANIFEST: xml, RESOURCES: table}
        check_stop()
        # A fresh ZIP drops the old APK signing block. Retain non-signature META-INF data.
        with ZipFile(dest, "x") as result:
            for name, info in entries.items():
                check_stop()
                require(info.compress_type in (ZIP_STORED, ZIP_DEFLATED), "Unsupported compression")
                content = changed[name] if name in changed else original.read(info)
                proof[name] = (info.compress_type, hashlib.sha256(content).digest())
                result.writestr(ZipInfo(name, info.date_time), content, compress_type=info.compress_type)
    return proof


def verify(path, proof, check_stop):
    with ZipFile(path) as result:
        require(set(result.namelist()) == proof.keys() == payloads(result).keys(), "Changed APK entry set")
        for entry in result.infolist():
            check_stop()
            require((entry.compress_type, hashlib.sha256(result.read(entry)).digest()) == proof[entry.filename],
                    f"APK payload mismatch: {entry.filename}")


def prepare(args):
    basic = Path(__file__).resolve().parents[4]
    sys.path.insert(0, str(basic / ".agents/skills/studio-ops/scripts"))
    import game_run

    output = args.output.absolute()
    source = args.input.absolute()
    cache = Path(os.environ["STUDIO_CACHE_DIR"])
    cached = source.is_relative_to(cache)
    game_run.validate(GAME, output=output, cache_path=source if cached else None)
    root = (cache / "p/Builds/Android" if cached else basic / "005_Tests" / GAME / "runs")
    source = game_run.storage.checked_path(source, root)
    require(source.is_file() and source.suffix.lower() == ".apk", "Expected managed game APK input")
    require(output.suffix.lower() == ".apk" and not os.path.lexists(output), "Use a new output APK")
    require(1 <= args.version_code <= 2_100_000_000, "Invalid versionCode")
    digest = args.sha256.lower()
    require(re.fullmatch("[0-9a-f]{64}", digest) and sha256(source) == digest, "Input SHA-256 mismatch")
    zipalign = (args.build_tools / "zipalign.exe").resolve(strict=True)
    game_run.check_stop()
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent, prefix="qa-apk-") as folder:
        raw = Path(folder) / "raw.apk"
        ready = Path(folder) / "aligned.apk"
        proof = rebuild(source, raw, args.version_code, game_run.check_stop)
        # -P 16 aligns stored .so files to 16 KiB. Compressed libraries remain compressed.
        for options in (["-P", "16", "4", raw, ready], ["-c", "-P", "16", "4", ready]):
            game_run.check_stop()
            subprocess.run([zipalign, *options], check=True, stdout=subprocess.DEVNULL, timeout=180)
        verify(ready, proof, game_run.check_stop)
        require(sha256(source) == digest, "Input changed during preparation")
        result = dict(package=QA_PACKAGE, versionCode=args.version_code, sha256=sha256(ready),
                      inputSha256=digest, output=str(output), payloadCount=len(proof))
        game_run.check_stop()
        # On Windows rename refuses an existing destination, including a racing writer.
        ready.rename(output)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, required=True)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--version-code", type=int, required=True)
    parser.add_argument("--build-tools", type=Path, required=True)
    try:
        print(json.dumps(prepare(parser.parse_args()), ensure_ascii=False))
    except (ValueError, KeyError, IndexError, BadZipFile, struct.error, OSError, subprocess.SubprocessError) as exc:
        parser.error(str(exc))


if __name__ == "__main__":
    main()

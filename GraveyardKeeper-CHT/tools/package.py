"""Verify a Release build and write the player and source ZIPs."""
import argparse
import hashlib
import json
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
OPENCC = ("ST.bin", "TWVariants.bin")

NAME = "GraveyardKeeper-CHT"
DLL = "GraveyardKeeper.TraditionalChinese.dll"
PROJECT = "src/TraditionalChinese.csproj"
LICENSES = (
    "THIRD_PARTY_NOTICES.md", "LICENSE.Nightgazer.txt",
    "dictionaries/LICENSE.OpenCC", "dictionaries/manifest.json",
)
BINARIES = (
    "assets/Nightgazer12.bin", "assets/lines.bin", "assets/post-overrides.bin",
    *(f"dictionaries/{filename}" for filename in OPENCC),
)
SOURCES = (
    ".gitignore", ".gitattributes", "README.md", "NuGet.Config", "EmbeddedOpenCc.props",
    PROJECT, "src/BitmapGlyphs.cs", "src/FontAtlas.cs", "src/Plugin.cs", "src/Translation.cs", "src/ModLanguages.cs",
    "tools/build_bitmap.py", "tools/package.py", "LICENSE.WenQuanYi.txt", "assets/WenQuanYi12.bin",
    "tests/Smoke.cs", "tests/audit.py",
)


def package(path, files):
    # Fixed entry metadata keeps the archive reproducible across workspaces.
    with ZipFile(path, "w") as archive:
        for name, content in sorted(files.items()):
            archive.writestr(ZipInfo(name), content, compress_type=ZIP_DEFLATED)
    print(f"Created {path.name} ({len(files)} files)")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-only", action="store_true", help="Create only the source archive")
    args = parser.parse_args()
    version = ET.parse(ROOT / PROJECT).findtext("PropertyGroup/Version")
    name = f"{NAME}-v{version}"
    if not args.source_only:
        plugin = (ROOT / "src/bin/Release/net472" / DLL).read_bytes()
        if b"tw.gyk.cht.smoke" in plugin or b"CHT Smoke Test" in plugin:
            raise SystemExit("Rebuild without -p:Smoke=true before packaging")
        if b"lines.tsv" in plugin or b"post-overrides.tsv" in plugin:
            raise SystemExit("Build contains a legacy text glossary")
        if f'"{version}"' not in (ROOT / "src/Plugin.cs").read_text(encoding="utf-8"):
            raise SystemExit("Update the BepInEx version in Plugin.cs")
        for item in [*BINARIES, *LICENSES]:
            if (ROOT / item).read_bytes() not in plugin:
                raise SystemExit(f"Rebuild with the current {item}")

    sources = set(SOURCES) | set(BINARIES) | set(LICENSES)
    manifest = json.loads((ROOT / "dictionaries/manifest.json").read_text(encoding="utf-8-sig"))
    for filename in (*OPENCC, "LICENSE.OpenCC"):
        item = "dictionaries/" + filename
        record = manifest["files"][filename]
        if hashlib.sha256((ROOT / item).read_bytes()).hexdigest() != record["sha256"]:
            raise SystemExit(f"Checksum mismatch for {item}")
    source_files = {f"{NAME}/{item}": (ROOT / item).read_bytes() for item in sources}
    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    if not args.source_only:
        package(dist / f"{name}.zip", {f"BepInEx/plugins/TraditionalChinese/{DLL}": plugin})
    package(dist / f"{name}-source.zip", source_files)


if __name__ == "__main__":
    main()

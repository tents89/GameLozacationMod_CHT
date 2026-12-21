"""Package a Release build and reproducible sources. Run from any directory."""
from pathlib import Path
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
dist = root / "dist"
dist.mkdir(exist_ok=True)
project = ET.parse(root / "src/TraditionalChinese.csproj")
version = project.findtext("PropertyGroup/Version")
name = f"GraveyardKeeper-CHT-v{version}"
dll = root / "src/bin/Release/net472/GraveyardKeeper.TraditionalChinese.dll"
plugin = dll.read_bytes()
if b"tw.gyk.cht.smoke" in plugin or b"CHT Smoke Test" in plugin:
    raise SystemExit("Rebuild without -p:Smoke=true before packaging")
if (root / "assets/Nightgazer12.bin").read_bytes() not in plugin:
    raise SystemExit("Rebuild the DLL with the current bitmap")
with ZipFile(dist / f"{name}.zip", "w", ZIP_DEFLATED) as z:
    z.writestr("BepInEx/plugins/TraditionalChinese/" + dll.name, plugin)

# Only project inputs belong in the source package. In particular, never
# include the translated game data, Steam files, local backups, or game DLLs.
patterns = [
    ".gitignore", "README.md", "EmbeddedOpenCc.props", "NuGet.Config",
    "LICENSE.Nightgazer.txt", "THIRD_PARTY_NOTICES.md", "Nightgazer12.ttf",
    "assets/Nightgazer12.bin", "dictionaries/*.txt", "dictionaries/*.json",
    "dictionaries/LICENSE.OpenCC", "glossary/*.tsv", "src/*.cs", "src/*.csproj",
    "tools/*.py", "tests/*.py", "tests/*.cs",
]
with ZipFile(dist / f"{name}-source.zip", "w", ZIP_DEFLATED) as z:
    for pattern in patterns:
        files = sorted(root.glob(pattern))
        if not files:
            raise FileNotFoundError(pattern)
        for path in files:
            z.write(path, "GraveyardKeeper-CHT/" + path.relative_to(root).as_posix())
print(f"Created {name}.zip and {name}-source.zip")

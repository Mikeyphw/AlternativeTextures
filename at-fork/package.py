import hashlib
import json
from pathlib import Path
import sys
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "AlternativeTextures"
VERSION = ET.parse(SOURCE / "AlternativeTextures.csproj").findtext(".//Version") + "-at.3"

def package(output):
    output.mkdir(parents=True, exist_ok=True)
    dll = SOURCE / "bin/Release/net6.0/AlternativeTextures.dll"
    if not dll.is_file() or dll.stat().st_size == 0:
        raise RuntimeError("Missing qualified mod DLL")
    manifest = json.loads((SOURCE / "manifest.json").read_text(encoding="utf-8-sig"))
    if manifest["UniqueID"] != "PeacefulEnd.AlternativeTextures" or manifest["EntryDll"] != dll.name:
        raise RuntimeError("Unexpected mod identity")
    manifest["Version"] = VERSION
    manifest["UpdateKeys"] = ["GitHub:Mikeyphw/AlternativeTextures"]
    target = output / f"AlternativeTextures-{VERSION}.zip"
    assets = sorted((SOURCE / "Framework/Assets").glob("*.png"))
    translations = sorted((SOURCE / "i18n").glob("*.json"))
    if not assets or not translations or not (SOURCE / "i18n/default.json").is_file():
        raise RuntimeError("Missing expected content")
    with zipfile.ZipFile(target, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("AlternativeTextures/manifest.json", json.dumps(manifest, indent=2)+"\n")
        archive.write(dll, "AlternativeTextures/AlternativeTextures.dll")
        for path in assets + translations:
            archive.write(path, "AlternativeTextures/" + path.relative_to(SOURCE).as_posix())
    with zipfile.ZipFile(target) as archive:
        if archive.testzip() is not None:
            raise RuntimeError("Invalid zip")
    receipt = {"filename": target.name, "sha256": hashlib.sha256(target.read_bytes()).hexdigest(), "version": VERSION}
    (output / "at-receipt.json").write_text(json.dumps(receipt, indent=2)+"\n")

if __name__ == "__main__":
    package(Path(sys.argv[1]))

"""Make the x64 Windows manager ZIP. Requires three verified upstream redistributable archives, no game resources."""
import argparse
import hashlib
import pathlib
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
FILES = {
    "python-3.13.17-embed-amd64.zip": "9e35319bffedab8b36ad44d8f377cb4f1733bcec257a0b6d04d94f01486ddb38",
    "pillow-13.0.0-cp313-cp313-win_amd64.whl": "9dda0788a9932776a75d8bcc020076edc308ce2508b51f6739a45e3158b3fc42",
    "texture2ddecoder-1.0.6-cp311-abi3-win_amd64.whl": "1bad8209d9dfbfc7daf13ea2e545236ea2bbc1e423b2992b6e7563909975a47b",
}
TOOLS = [
    "extract_catalog.py", "extract_cards.py", "normalize_cards.py",
    "verify_catalog.py", "verify_cards.py", "prepare_local.py",
    "reference-size-hints.json", "requirements.txt",
]
RUNTIME = "BepInEx/RecipeViewer-runtime/"
def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime", required=True, type=pathlib.Path)
    parser.add_argument("--dll", required=True, type=pathlib.Path)
    parser.add_argument("--out", required=True, type=pathlib.Path)
    args = parser.parse_args()
    names = set()
    def write(z, name, data):
        path = pathlib.PurePosixPath(name)
        if path.is_absolute() or ".." in path.parts or "\\" in name or ":" in name or name.casefold() in names:
            raise ValueError("Unsafe or duplicate path: " + name)
        names.add(name.casefold())
        z.writestr(name, data, compress_type=zipfile.ZIP_DEFLATED)
    for file, digest in FILES.items():
        if hashlib.sha256((args.runtime / file).read_bytes()).hexdigest() != digest:
            raise ValueError("Bad dependency checksum: " + file)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(args.out, "x", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        write(z, "BepInEx/plugins/Overcooked2RecipeViewer.dll", args.dll.read_bytes())
        for file in FILES:
            with zipfile.ZipFile(args.runtime / file) as source:
                for info in source.infolist():
                    if not info.is_dir():
                        write(z, RUNTIME + info.filename, source.read(info))
        for file in TOOLS:
            write(z, RUNTIME + "tools/" + file, (ROOT / "tools" / file).read_bytes())
        for file in ["LICENSE", "LICENSE-MIT", "THIRD-PARTY.md"]:
            write(z, RUNTIME + "notices/" + file, (ROOT / file).read_bytes())
    print("Created", args.out, "with", len(names), "files")
if __name__ == "__main__":
    main()

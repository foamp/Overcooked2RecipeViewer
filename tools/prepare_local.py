"""Prepare game-owned recipe data locally; no network, game writes or third-party installation."""
import argparse
import contextlib
import msvcrt
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import time
import traceback
import uuid

NAME = "Overcooked2RecipeViewer-assets"
TOOLS = pathlib.Path(__file__).resolve().parent

def run(log, script, *args):
    subprocess.run(
        [sys.executable, str(TOOLS / script), *map(str, args)],
        check=True, stdout=log, stderr=subprocess.STDOUT,
        timeout=1800, creationflags=subprocess.CREATE_NO_WINDOW,
    )

@contextlib.contextmanager
def lock(path):
    with path.open("a+b") as f:
        if path.stat().st_size == 0:
            f.write(b"0")
            f.flush()
        deadline = time.monotonic() + 1800
        while True:
            f.seek(0)
            try:
                msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
                break
            except OSError:
                if time.monotonic() >= deadline:
                    raise TimeoutError("Another local game resource preparation is still running.")
                time.sleep(1)
        try:
            yield
        finally:
            f.seek(0)
            msvcrt.locking(f.fileno(), msvcrt.LK_UNLCK, 1)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", required=True, type=pathlib.Path)
    parser.add_argument("--output", required=True, type=pathlib.Path)
    args = parser.parse_args()
    game = args.game.resolve(strict=True)
    target = args.output
    if target.name != NAME or target.parent.name.lower() != "config":
        raise ValueError("Output must be the recipe viewer asset folder within BepInEx/config.")
    target.parent.mkdir(parents=True, exist_ok=True)
    target = target.parent.resolve() / NAME
    if target.is_symlink() or (target.exists() and target.resolve() != target):
        raise ValueError("Refusing to replace redirected asset folder.")
    if not (game / "Overcooked2_Data/Managed/Assembly-CSharp.dll").is_file():
        raise ValueError("Invalid game folder.")
    with lock(target.parent / (NAME + ".lock")):
        with (target.parent / (NAME + ".log")).open("w", encoding="utf-8", buffering=1) as log:
            try:
                with tempfile.TemporaryDirectory(prefix="oc2-recipe-local-") as tmp:
                    work = pathlib.Path(tmp)
                    catalog = work / "catalog.json"
                    raw = work / "raw"
                    assets = work / "assets"
                    cards = assets / "cards"
                    run(log, "extract_catalog.py", "--game", game, "--out", catalog)
                    run(log, "verify_catalog.py", catalog)
                    run(log, "extract_cards.py", "--game", game, "--catalog", catalog, "--out", raw, "--coin")
                    run(log, "verify_cards.py", "--catalog", catalog, "--cards", raw)
                    run(log, "normalize_cards.py", "--input", raw, "--output", cards, "--alpha", work / "alpha.csv")
                    run(log, "verify_cards.py", "--catalog", catalog, "--cards", cards)
                    shutil.copyfile(catalog, assets / "catalog.json")
                    # Stage on the same volume before swapping the generated cache. Other config and history are untouched.
                    token = uuid.uuid4().hex
                    stage = target.parent / (NAME + ".stage-" + token)
                    backup = target.parent / (NAME + ".backup-" + token)
                    shutil.copytree(assets, stage)
                    old = False
                    try:
                        if target.exists():
                            os.replace(target, backup)
                            old = True
                        os.replace(stage, target)
                    except OSError:
                        if old and not target.exists():
                            os.replace(backup, target)
                        raise
                log.write("Recipe resources prepared successfully.\n")
                return 0
            except Exception:
                traceback.print_exc(file=log)
                return 1

if __name__ == "__main__":
    raise SystemExit(main())

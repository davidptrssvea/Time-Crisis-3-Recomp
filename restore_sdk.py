"""Restore one pinned dependency from the complete release source ZIP, offline."""
from pathlib import Path
import argparse
import hashlib
import shutil
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parent
SDK = "base/dependencies/windows.zip"
SOURCE_SHA256 = "7454d7aa3bd6cceb310e7d8085823bbb30b515d672df5460e57cd038d1b27cb6"


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path, help="Path to TC3-0.1.3-Source.zip")
    args = parser.parse_args()
    expected = next(row.split("  ", 1)[0] for row in
                    (ROOT / "SOURCE-SHA256.txt").read_text(encoding="utf-8").splitlines()
                    if row.endswith("  " + SDK))
    target = ROOT / SDK
    if digest(args.archive) != SOURCE_SHA256:
        parser.error("Expected the complete TC3-0.1.3-Source.zip release asset.")
    if target.exists():
        if digest(target) != expected:
            parser.error("Existing SDK differs. Move it aside before restoring.")
        print("SDK already verified.")
        return
    with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
        staged = Path(tmp) / "windows.zip"
        with zipfile.ZipFile(args.archive) as source, source.open(SDK) as src:
            with staged.open("xb") as dst:
                shutil.copyfileobj(src, dst)
        if digest(staged) != expected:
            parser.error("SDK checksum mismatch.")
        staged.rename(target)
    print("SDK restored and verified.")


if __name__ == "__main__":
    main()

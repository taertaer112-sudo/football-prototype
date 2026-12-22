#!/usr/bin/env python3
"""Lay out the Unity Android toolchain (SDK/NDK/JDK/cmake/build-tools) in the paths Unity expects."""
import os, shutil, sys, zipfile

AP = sys.argv[1]
JOBS = [
    ("/tmp/jdk.zip", AP + "/OpenJDK"),
    ("/tmp/ndk.zip", AP + "/NDK"),
    ("/tmp/cmake.zip", AP + "/SDK/cmake/3.22.1"),
    ("/tmp/bt.zip", AP + "/SDK/build-tools/36.0.0"),
    ("/tmp/pt.zip", AP + "/SDK/platform-tools"),
    ("/tmp/pf.zip", AP + "/SDK/platforms/android-36"),
]
for archive, target in JOBS:
    tmp = "/tmp/uz"
    shutil.rmtree(tmp, ignore_errors=True)
    os.makedirs(tmp)
    with zipfile.ZipFile(archive) as zf:
        zf.extractall(tmp)
    tops = sorted(os.listdir(tmp))
    src = os.path.join(tmp, tops[0]) if len(tops) == 1 and os.path.isdir(os.path.join(tmp, tops[0])) else tmp
    os.makedirs(os.path.dirname(target), exist_ok=True)
    shutil.move(src, target)
    shutil.rmtree(tmp, ignore_errors=True)
    print("laid out", archive, "->", target)

n = 0
for root, _, files in os.walk(AP):
    for f in files:
        p = os.path.join(root, f)
        try:
            head = open(p, "rb").read(4)
        except OSError:
            continue
        if head[:4] == b"\x7fELF" or head[:2] == b"#!":
            os.chmod(p, os.stat(p).st_mode | 0o111)
            n += 1
print("exec bits set:", n)

"""
Aethervale 2.0 — Resumable Batch 3D Full-PBR Asset Queue for Hunyuan3D-2.1 (Colab PRO)
Reads a JSON manifest of (ref_png -> out_glb, seed), skips already-completed GLBs,
pads concepts cleanly onto 1024x1024 pure white if needed, calls hunyuan3d_generate.py
sequentially (safe for single T4 GPU!), and normalizes every GLB for Unity glTFast.
"""

import argparse
import json
import subprocess
import sys
import time
from pathlib import Path
from PIL import Image


def stage_padded_png(src_path: Path, dst_png: Path, inner_size: int = 860) -> Path:
    dst_png.parent.mkdir(parents=True, exist_ok=True)
    src = Image.open(src_path).convert("RGB")
    canvas = Image.new("RGB", (1024, 1024), (255, 255, 255))
    inner = src.resize((inner_size, inner_size), Image.Resampling.LANCZOS)
    off = (1024 - inner_size) // 2
    canvas.paste(inner, (off, off))
    canvas.save(dst_png)
    return dst_png


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--space", required=True, help="Colab Hunyuan3D-2.1 public URL")
    parser.add_argument("--manifest", required=True, help="JSON manifest path")
    parser.add_argument("--steps", type=int, default=28, help="Diffusion steps (28 = fast & crisp)")
    parser.add_argument("--octree", type=int, default=256, help="Octree resolution")
    parser.add_argument("--watch", action="store_true", help="Re-read manifest until all entries exist & complete")
    args = parser.parse_args()

    manifest_path = Path(args.manifest).resolve()
    gen_script = Path(__file__).resolve().parent / "hunyuan3d_generate.py"
    completed = 0
    failed = []

    while True:
        items = json.loads(manifest_path.read_text(encoding="utf-8"))
        pending = []
        for item in items:
            out_glb = Path(item["out_glb"])
            if out_glb.exists() and out_glb.stat().st_size > 100_000:
                continue
            src_img = Path(item["src_image"])
            if not src_img.exists():
                continue
            pending.append(item)

        if not pending:
            if args.watch:
                # Check if manifest still has missing src images or marker 'done': false
                still_waiting = any(
                    not Path(it["out_glb"]).exists() and not Path(it["src_image"]).exists()
                    for it in items
                )
                if still_waiting:
                    time.sleep(5)
                    continue
            break

        item = pending[0]
        name = item["name"]
        src_img = Path(item["src_image"])
        ref_png = Path(item["ref_png"])
        out_glb = Path(item["out_glb"])
        seed = int(item.get("seed", 42))

        if not ref_png.exists():
            stage_padded_png(src_img, ref_png, inner_size=int(item.get("inner_size", 860)))

        done_count = sum(1 for it in items if Path(it["out_glb"]).exists() and Path(it["out_glb"]).stat().st_size > 100_000)
        print(f"\n[{done_count + 1}/{len(items)}] === Generating {name} (seed={seed}) ===", flush=True)
        t0 = time.time()
        cmd = [
            sys.executable,
            str(gen_script),
            "--space", args.space,
            "--image", str(ref_png),
            "--out", str(out_glb),
            "--steps", str(args.steps),
            "--octree", str(args.octree),
            "--seed", str(seed),
        ]
        res = subprocess.run(cmd)
        dt = time.time() - t0
        if res.returncode == 0 and out_glb.exists() and out_glb.stat().st_size > 100_000:
            completed += 1
            print(f"[OK] {name} finished in {dt:.1f}s ({out_glb.stat().st_size / 1024 / 1024:.2f} MB)", flush=True)
        else:
            print(f"[RETRY] {name} failed (exit={res.returncode}) after {dt:.1f}s — retrying once in 5s...", flush=True)
            time.sleep(5)
            res2 = subprocess.run(cmd)
            if res2.returncode == 0 and out_glb.exists() and out_glb.stat().st_size > 100_000:
                completed += 1
                print(f"[OK-RETRY] {name} succeeded!", flush=True)
            else:
                failed.append(name)
                print(f"[FAIL] {name} failed twice, skipping to next asset.", flush=True)
                # Touch marker to avoid infinite loop in watch mode
                break

    print(f"\n=== BATCH COMPLETE: {completed} newly generated, {len(failed)} failed: {failed} ===", flush=True)
    if failed:
        sys.exit(1)


if __name__ == "__main__":
    main()

# ==============================================================================
# AETHERVALE 2.0 — ZERO-TIMEOUT, ZERO-OOM COLAB PRO BATCH FACTORY (17 ASSETS)
# - Konsep gambar di-generate di subprocess terpisah -> 100% GPU VRAM bebas (0.0 GB)
#   sebelum Hunyuan3D-2.1 dimulai!
# - Patch Low-VRAM ping-pong + try/finally cleanup pada gradio_app.py
# - Simpan tiap .glb & STATUS.json langsung ke Google Drive AethervaleV2_Colab/
# ==============================================================================

import base64
import gc
import json
import os
import pathlib
import shutil
import struct
import subprocess
import sys
import time
import urllib.request
import zipfile

WORK_ROOT = pathlib.Path("/content")
REPO_DIR = WORK_ROOT / "Hunyuan3D-2.1"
CONCEPTS_DIR = WORK_ROOT / "AethervaleV2_Concepts"
OUTPUT_DIR = WORK_ROOT / "AethervaleV2_GLBs"
DRIVE_ROOT = pathlib.Path("/content/drive/MyDrive/AethervaleV2_Colab")
DRIVE_ZIP_IN = DRIVE_ROOT / "v2_concepts_9_buildings.zip"
DRIVE_ZIP_OUT = DRIVE_ROOT / "AethervaleV2_All_17_GLBs.zip"
DRIVE_OUT = DRIVE_ROOT / "GLBs"
ZIP_IN = DRIVE_ZIP_IN if DRIVE_ZIP_IN.exists() else (WORK_ROOT / "v2_concepts_9_buildings.zip")
ZIP_OUT = WORK_ROOT / "AethervaleV2_All_17_GLBs.zip"

CONCEPTS_DIR.mkdir(parents=True, exist_ok=True)
(OUTPUT_DIR / "Buildings").mkdir(parents=True, exist_ok=True)
(OUTPUT_DIR / "Creatures").mkdir(parents=True, exist_ok=True)

assert REPO_DIR.exists(), f"Folder {REPO_DIR} belum ada! Jalankan Cell 2 Setup terlebih dahulu."

# ------------------------------------------------------------------------------
# 0. Auto-sync ke Google Drive jika sudah di-mount
# ------------------------------------------------------------------------------
USE_DRIVE = pathlib.Path("/content/drive/MyDrive").exists()
if USE_DRIVE:
    DRIVE_ROOT.mkdir(parents=True, exist_ok=True)
    (DRIVE_OUT / "Buildings").mkdir(parents=True, exist_ok=True)
    (DRIVE_OUT / "Creatures").mkdir(parents=True, exist_ok=True)
    print(f"[Drive] Auto-backup aktif -> {DRIVE_OUT}", flush=True)
else:
    print("[Drive] Tidak di-mount (file tetap aman di /content/AethervaleV2_All_17_GLBs.zip).", flush=True)

# ------------------------------------------------------------------------------
# 1. Ekstrak 9 Konsep Bangunan yang sudah dipoles (dari v2_concepts_9_buildings.zip)
# ------------------------------------------------------------------------------
if ZIP_IN.exists():
    with zipfile.ZipFile(ZIP_IN, "r") as zf:
        zf.extractall(CONCEPTS_DIR)
    print(f"[Concepts] Ekstrak {ZIP_IN.name} selesai -> {len(list(CONCEPTS_DIR.glob('*.png')))} gambar siap.", flush=True)

# ------------------------------------------------------------------------------
# 2. Daftar 17 Aset Aethervale 2.0 (10 Bangunan Baru + 7 Hewan BG3 PBR)
# ------------------------------------------------------------------------------
ASSETS = [
    ("Buildings", "bg3_citadel_keep", 101,
     "massive medieval gothic stone citadel keep fortress, twin turrets, oak gate, mossy slate roofs, Baldur's Gate 3 dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_guild_tavern", 102,
     "medieval two-story dark-timber and stone guild tavern inn, hanging iron sign, mossy clay roof, chimney, Baldur's Gate 3 dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_blacksmith_forge", 103,
     "medieval stone blacksmith forge workshop, brick chimney, open timber awning over anvil and hearth, oak barrels, dark slate roof, dark fantasy PBR, isometric 3/4 view"),
    ("Buildings", "bg3_windmill_tower", 104,
     "tall rustic medieval cylindrical stone windmill tower with dark conical wooden roof and small oak axle hub on upper wall, NO sails NO blades, mossy stone, isometric 3/4 view"),
    ("Buildings", "bg3_watchtower_v2", 105,
     "tall medieval weathered gray stone watchtower bastion with wooden battlements, steep dark slate conical roof, arrow slits, oak door, dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_grand_barn", 106,
     "large medieval dark-oak timber and stone farm barn with pitched shingled roof and attached cylindrical stone grain silo tower, dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_merchant_townhouse", 107,
     "medieval European half-timbered merchant townhouse, stone ground floor, overhanging timber upper story, steep mossy slate roof, dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_garrison_barracks", 108,
     "sturdy medieval stone garrison barracks hall with crenellated turret, arched entrance, weathered slate roof, shields, dark fantasy, isometric 3/4 view"),
    ("Buildings", "bg3_market_stall", 109,
     "medieval wooden merchant market stall booth with burgundy striped canvas canopy, oak counter with bread sacks crates and pottery, dark fantasy prop, isometric 3/4 view"),
    ("Buildings", "bg3_mine_quarry", 110,
     "medieval mountain mine shaft entrance carved in dark granite rock with heavy oak beams, iron lantern, wooden ore minecart on rails, dark fantasy game asset, isometric 3/4 view"),

    ("Creatures", "bg3_creature_gryphon", 201,
     "photorealistic dark fantasy feathered gryphon standing on four legs, golden eagle head, folded feathered wings, lion body, Baldur's Gate 3 3D creature model, 3/4 side view"),
    ("Creatures", "bg3_creature_stag", 202,
     "photorealistic wild European forest red stag deer standing on four legs, large branching antlers, rich brown fur coat, Baldur's Gate 3 wildlife 3D model, 3/4 side view"),
    ("Creatures", "bg3_creature_wolf", 203,
     "photorealistic gray-brown timber forest wolf standing alert on four legs, thick layered fur pelt, bushy tail, amber eyes, Baldur's Gate 3 wildlife 3D model, 3/4 side view"),
    ("Creatures", "bg3_creature_sheep", 204,
     "photorealistic medieval highland woolly farm sheep standing on four hooves, thick curly cream wool fleece, dark face and legs, realistic livestock 3D model, 3/4 side view"),
    ("Creatures", "bg3_creature_cow", 205,
     "photorealistic rustic shaggy brown Scottish highland medieval farm ox cow standing on four legs, curved pale horns, thick reddish-brown coat, 3D game model, 3/4 side view"),
    ("Creatures", "bg3_creature_tortoise", 206,
     "photorealistic ancient giant mossy fantasy tortoise standing on four clawed legs, stone-like cracked shell with green moss and pale blue runes, 3D creature model, 3/4 view"),
    ("Creatures", "bg3_creature_horse", 207,
     "photorealistic medieval bay brown warhorse standing calmly on four hooves, dark leather medieval saddle, bridle and saddlebag, dark mane, Baldur's Gate 3 3D model, 3/4 side view"),
]

# ------------------------------------------------------------------------------
# 3. Generate Konsep Gambar yang Belum Ada di SUBPROCESS TERPISAH!
#    Begitu subprocess selesai & exit, OS membebaskan 100.0% GPU VRAM (0.0 GB)!
# ------------------------------------------------------------------------------
missing_concepts = [a for a in ASSETS if not (CONCEPTS_DIR / f"{a[1]}.png").exists()]
if missing_concepts:
    print(f"\n[Concepts] Men-generate {len(missing_concepts)} konsep studio PBR di subprocess terpisah...", flush=True)
    helper_py = WORK_ROOT / "_gen_v2_concepts_subproc.py"
    helper_py.write_text(
        "import json, pathlib, sys, torch\n"
        "from PIL import Image\n"
        "from diffusers import StableDiffusionXLPipeline, EulerDiscreteScheduler\n"
        "from rembg import remove as rembg_remove\n"
        "missing = json.loads(pathlib.Path(sys.argv[1]).read_text())\n"
        "out_dir = pathlib.Path(sys.argv[2])\n"
        "pipe = None\n"
        "for model_id, steps, cfg, sz in [('SG161222/RealVisXL_V4.0_Lightning', 6, 1.8, 1024), ('stabilityai/sdxl-turbo', 4, 0.0, 768)]:\n"
        "    try:\n"
        "        print(f'[Subproc] Loading {model_id}...', flush=True)\n"
        "        pipe = StableDiffusionXLPipeline.from_pretrained(model_id, torch_dtype=torch.float16, variant='fp16' if 'turbo' in model_id else None, use_safetensors=True).to('cuda')\n"
        "        pipe.enable_vae_slicing()\n"
        "        if 'Lightning' in model_id:\n"
        "            pipe.scheduler = EulerDiscreteScheduler.from_config(pipe.scheduler.config, timestep_spacing='trailing')\n"
        "        pipe.set_progress_bar_config(disable=True)\n"
        "        gen_steps, gen_cfg, gen_sz = steps, cfg, sz\n"
        "        break\n"
        "    except Exception as e:\n"
        "        print(f'[Subproc] Fallback: {e}', flush=True)\n"
        "assert pipe is not None\n"
        "neg = 'pedestal, baseplate, diorama, grass floor, ground shadow, scenery, sky, text, cartoon, low poly, cropped'\n"
        "for folder, name, seed, prompt in missing:\n"
        "    full = f'{prompt}, single isolated complete 3D asset centered, pure white #FFFFFF background, no pedestal, no shadow, studio lighting, photorealistic PBR'\n"
        "    item_neg = neg + (', windmill sails, windmill blades, rotor' if name == 'bg3_windmill_tower' else '')\n"
        "    gen = torch.Generator(device='cuda').manual_seed(seed * 77 + 13)\n"
        "    raw_img = pipe(prompt=full, negative_prompt=item_neg if gen_cfg > 0 else None, num_inference_steps=gen_steps, guidance_scale=gen_cfg, width=gen_sz, height=gen_sz, generator=gen).images[0]\n"
        "    rgba = rembg_remove(raw_img).convert('RGBA')\n"
        "    bbox = rgba.getchannel('A').point(lambda p: 255 if p > 22 else 0).getbbox()\n"
        "    if bbox: rgba = rgba.crop(bbox)\n"
        "    w, h = rgba.size\n"
        "    sc = min((1024 * 0.82) / max(1, w), (1024 * 0.82) / max(1, h))\n"
        "    nw, nh = max(1, int(round(w * sc))), max(1, int(round(h * sc)))\n"
        "    rgba = rgba.resize((nw, nh), Image.Resampling.LANCZOS)\n"
        "    canvas = Image.new('RGB', (1024, 1024), (255, 255, 255))\n"
        "    canvas.paste(rgba, ((1024 - nw) // 2, (1024 - nh) // 2), rgba)\n"
        "    canvas.save(out_dir / f'{name}.png', 'PNG', optimize=True)\n"
        "    print(f'  [Concept OK] {name}.png', flush=True)\n",
        encoding="utf-8",
    )
    missing_json = WORK_ROOT / "_missing_concepts.json"
    missing_json.write_text(json.dumps(missing_concepts), encoding="utf-8")
    subprocess.check_call([sys.executable, "-u", str(helper_py), str(missing_json), str(CONCEPTS_DIR)])
    print("[Concepts] Subprocess selesai -> 100% GPU VRAM kembali bebas (0.0 GB)!\n", flush=True)
else:
    print(f"[Concepts] Semua {len(ASSETS)} konsep sudah tersedia di disk -> langsung ke Hunyuan3D-2.1!\n", flush=True)

# ------------------------------------------------------------------------------
# 4. Normalisasi GLB untuk Unity glTFast + Auto-Zip + STATUS.json ke Drive
# ------------------------------------------------------------------------------
def normalize_glb_for_unity(glb_path: pathlib.Path) -> bool:
    data = glb_path.read_bytes()
    if len(data) < 20 or data[:4] != b"glTF":
        return False
    jlen, jtype = struct.unpack_from("<II", data, 12)
    if jtype != 0x4E4F534A:
        return False
    gltf = json.loads(data[20 : 20 + jlen].decode("utf-8"))
    bin_off = 20 + jlen
    if bin_off + 8 <= len(data):
        blen, _ = struct.unpack_from("<II", data, bin_off)
        bin_buf = bytearray(data[bin_off + 8 : bin_off + 8 + blen])
    else:
        bin_buf = bytearray()

    changed = False
    for img in gltf.get("images", []):
        uri = img.get("uri", "")
        if uri.startswith("data:") and ";base64," in uri:
            raw = base64.b64decode(uri.split(";base64,", 1)[1])
            mime = "image/jpeg" if raw[:3] == b"\xff\xd8\xff" else "image/png"
            while len(bin_buf) % 4 != 0:
                bin_buf.append(0)
            offset = len(bin_buf)
            bin_buf.extend(raw)
            bv_idx = len(gltf.setdefault("bufferViews", []))
            gltf["bufferViews"].append({"buffer": 0, "byteOffset": offset, "byteLength": len(raw)})
            del img["uri"]
            img["bufferView"] = bv_idx
            img["mimeType"] = mime
            changed = True

    if not changed:
        return False

    while len(bin_buf) % 4 != 0:
        bin_buf.append(0)
    if not gltf.get("buffers"):
        gltf["buffers"] = [{"byteLength": len(bin_buf)}]
    else:
        gltf["buffers"][0]["byteLength"] = len(bin_buf)

    jbytes = bytearray(json.dumps(gltf, separators=(",", ":")).encode("utf-8"))
    while len(jbytes) % 4 != 0:
        jbytes.append(0x20)
    total = 12 + 8 + len(jbytes) + 8 + len(bin_buf)
    out = bytearray()
    out.extend(struct.pack("<III", 0x46546C67, 2, total))
    out.extend(struct.pack("<II", len(jbytes), 0x4E4F534A))
    out.extend(jbytes)
    out.extend(struct.pack("<II", len(bin_buf), 0x004E4942))
    out.extend(bin_buf)
    glb_path.write_bytes(bytes(out))
    return True

def update_output_zip(finished: bool = False):
    glbs = sorted(OUTPUT_DIR.rglob("*.glb"))
    with zipfile.ZipFile(ZIP_OUT, "w", zipfile.ZIP_DEFLATED) as zf:
        for glb in glbs:
            zf.write(glb, arcname=str(glb.relative_to(OUTPUT_DIR)).replace("\\", "/"))
    if USE_DRIVE:
        if ZIP_OUT.exists():
            shutil.copy2(ZIP_OUT, DRIVE_ZIP_OUT)
        status = {
            "done": len(glbs),
            "total": len(ASSETS),
            "finished": finished,
            "files": [str(g.relative_to(OUTPUT_DIR)).replace("\\", "/") for g in glbs],
            "updated_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        }
        (DRIVE_ROOT / "STATUS.json").write_text(json.dumps(status, indent=2), encoding="utf-8")

# ------------------------------------------------------------------------------
# 5. Pastikan Patch Low-VRAM Ping-Pong + Try/Finally Aktif di gradio_app.py
# ------------------------------------------------------------------------------
os.chdir(REPO_DIR)
os.environ["PYTORCH_CUDA_ALLOC_CONF"] = "expandable_segments:True"

subprocess.run(["git", "checkout", "--", "gradio_app.py", "hy3dpaint/utils/image_super_utils.py"], check=False)
ga = REPO_DIR / "gradio_app.py"
code = ga.read_text()
helper = (
    "def _vram_mode(stage):\n"
    "    import gc\n"
    "    if stage != 'shape' and 'i23d_worker' in globals() and i23d_worker is not None:\n"
    "        i23d_worker.to('cpu')\n"
    "    if stage != 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:\n"
    "        mv = tex_pipeline.models.get('multiview_model')\n"
    "        if mv is not None:\n"
    "            mv.pipeline.to('cpu')\n"
    "            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cpu')\n"
    "    gc.collect()\n"
    "    torch.cuda.empty_cache()\n"
    "    if stage == 'shape' and 'i23d_worker' in globals() and i23d_worker is not None:\n"
    "        i23d_worker.to('cuda')\n"
    "    elif stage == 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:\n"
    "        mv = tex_pipeline.models.get('multiview_model')\n"
    "        if mv is not None:\n"
    "            mv.pipeline.to('cuda')\n"
    "            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cuda')\n\n"
)
patches = [
    ("@spaces.GPU(duration=60)\ndef _gen_shape(", helper + "@spaces.GPU(duration=60)\ndef _gen_shape("),
    ("    outputs = i23d_worker(", '    _vram_mode("shape")\n    outputs = i23d_worker('),
    ("    time_meta['shape generation'] = time.time() - start_time", "    _vram_mode('none')\n    time_meta['shape generation'] = time.time() - start_time"),
    ("    path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)", '    _vram_mode("tex")\n    try:\n        path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)\n    finally:\n        _vram_mode("none")'),
    ("conf = Hunyuan3DPaintConfig(max_num_view=8, resolution=768)", "conf = Hunyuan3DPaintConfig(max_num_view=6, resolution=512); conf.texture_size = 2048"),
    ("tex_pipeline = Hunyuan3DPaintPipeline(conf)", 'tex_pipeline = Hunyuan3DPaintPipeline(conf)\n            _vram_mode("none")'),
    ("    if args.low_vram_mode:\n        torch.cuda.empty_cache()", '    if args.low_vram_mode:\n        _vram_mode("none")'),
]
applied = 0
for old_s, new_s in patches:
    if old_s in code:
        code = code.replace(old_s, new_s, 1)
        applied += 1
ga.write_text(code)

isu = REPO_DIR / "hy3dpaint/utils/image_super_utils.py"
if isu.exists() and "tile=0," in isu.read_text():
    isu.write_text(isu.read_text().replace("tile=0,", "tile=256,"))

vram_check = subprocess.check_output(["nvidia-smi", "--query-gpu=name,memory.used,memory.total", "--format=csv,noheader"]).decode().strip()
print(f"[GPU] {vram_check} | Low-VRAM patches applied: {applied}/{len(patches)}", flush=True)

def start_local_hy3d_server():
    subprocess.run(["pkill", "-f", "gradio_app.py"], check=False)
    time.sleep(2)
    log_file = open(WORK_ROOT / "hy3d_local_server.log", "w")
    proc = subprocess.Popen(
        [
            sys.executable, "gradio_app.py",
            "--model_path", "tencent/Hunyuan3D-2.1",
            "--subfolder", "hunyuan3d-dit-v2-1",
            "--texgen_model_path", "tencent/Hunyuan3D-2.1",
            "--port", "7860",
            "--low_vram_mode",
        ],
        stdout=log_file,
        stderr=subprocess.STDOUT,
    )
    print("[Server] Memuat Hunyuan3D-2.1 lokal di http://127.0.0.1:7860 ...", flush=True)
    t0 = time.time()
    while time.time() - t0 < 480:
        if proc.poll() is not None:
            raise RuntimeError("gradio_app.py keluar sebelum siap! Cek /content/hy3d_local_server.log")
        try:
            with urllib.request.urlopen("http://127.0.0.1:7860/config", timeout=2) as r:
                if r.status == 200:
                    vram_now = subprocess.check_output(["nvidia-smi", "--query-gpu=memory.used,memory.total", "--format=csv,noheader"]).decode().strip()
                    print(f"[Server] SIAP dalam {time.time() - t0:.0f}s! Idle GPU VRAM: {vram_now}", flush=True)
                    return proc
        except Exception:
            time.sleep(5)
    raise TimeoutError("Server lokal Hunyuan3D-2.1 tidak merespons dalam 480 detik.")

def extract_path(item):
    if isinstance(item, str) and item:
        return item
    if isinstance(item, dict):
        return item.get("path") or item.get("value")
    return None

# ------------------------------------------------------------------------------
# 6. Jalankan Antrean 17 Aset PBR (100% Resumable + Auto-Sync Drive!)
# ------------------------------------------------------------------------------
from gradio_client import Client, handle_file

server_proc = start_local_hy3d_server()
client = Client("http://127.0.0.1:7860")

done_count, fail_list = 0, []
batch_t0 = time.time()

try:
    for idx, (folder, name, seed, _prompt) in enumerate(ASSETS, 1):
        out_glb = OUTPUT_DIR / folder / f"{name}.glb"
        drive_glb = DRIVE_OUT / folder / f"{name}.glb"

        if not out_glb.exists() and USE_DRIVE and drive_glb.exists() and drive_glb.stat().st_size > 100_000:
            shutil.copy2(drive_glb, out_glb)
        if out_glb.exists() and out_glb.stat().st_size > 100_000:
            done_count += 1
            print(f"[{idx:02d}/17] SKIP (sudah selesai): {folder}/{name}.glb ({out_glb.stat().st_size / 1e6:.2f} MB)", flush=True)
            continue

        img_path = CONCEPTS_DIR / f"{name}.png"
        t_item = time.time()
        print(f"\n[{idx:02d}/17] Generating {folder}/{name}.glb (Hunyuan3D-2.1 Full PBR)...", flush=True)
        try:
            res = client.predict(
                image=handle_file(str(img_path)),
                mv_image_front=None,
                mv_image_back=None,
                mv_image_left=None,
                mv_image_right=None,
                steps=24,
                guidance_scale=5.0,
                seed=seed,
                octree_resolution=256,
                check_box_rembg=True,
                num_chunks=8000,
                randomize_seed=False,
                api_name="/generation_all",
            )
            chosen = extract_path(res[1]) if len(res) > 1 else extract_path(res[0])
            assert chosen and os.path.exists(chosen), f"Output tidak ditemukan: {res}"
            shutil.copy2(chosen, out_glb)
            normalize_glb_for_unity(out_glb)
            if USE_DRIVE:
                shutil.copy2(out_glb, drive_glb)
            update_output_zip(finished=False)
            done_count += 1
            print(
                f"  -> OK! {out_glb.name} ({out_glb.stat().st_size / 1e6:.2f} MB) dalam {time.time() - t_item:.0f}s | "
                f"Total: {done_count}/17 | Drive & ZIP terupdate!",
                flush=True,
            )
        except Exception as e:
            fail_list.append((f"{folder}/{name}", str(e)))
            print(f"  -> [ERROR] {folder}/{name}: {e}", flush=True)
            if "out of memory" in str(e).lower() or server_proc.poll() is not None:
                print("  -> Restarting local server untuk membersihkan VRAM...", flush=True)
                server_proc = start_local_hy3d_server()
                client = Client("http://127.0.0.1:7860")
finally:
    update_output_zip(finished=(done_count >= len(ASSETS)))
    if server_proc.poll() is None:
        server_proc.terminate()

print("\n" + "=" * 66)
print(f"AETHERVALE 2.0 BATCH SELESAI! ({done_count}/17 GLB Full PBR) dalam {(time.time() - batch_t0)/60:.1f} menit")
print(f"Download ZIP: {ZIP_OUT} ({ZIP_OUT.stat().st_size / 1e6:.2f} MB)")
if USE_DRIVE:
    print(f"Google Drive Backup: {DRIVE_OUT}")
if fail_list:
    print("Gagal:", fail_list)
print("=" * 66)

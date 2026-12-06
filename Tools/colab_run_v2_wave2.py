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
CONCEPTS_DIR = WORK_ROOT / "AethervaleV2_Wave2_Concepts"
OUTPUT_DIR = WORK_ROOT / "AethervaleV2_Wave2_GLBs"
DRIVE_ROOT = pathlib.Path("/content/drive/MyDrive/AethervaleV2_Colab")
DRIVE_ZIP_IN = DRIVE_ROOT / "v2_concepts_9_buildings.zip"
DRIVE_ZIP_OUT = DRIVE_ROOT / "AethervaleV2_Wave2_16_GLBs.zip"
DRIVE_OUT = DRIVE_ROOT / "Wave2_GLBs"
ZIP_IN = DRIVE_ZIP_IN if DRIVE_ZIP_IN.exists() else (WORK_ROOT / "v2_concepts_9_buildings.zip")
ZIP_OUT = WORK_ROOT / "AethervaleV2_Wave2_16_GLBs.zip"

CONCEPTS_DIR.mkdir(parents=True, exist_ok=True)
for _sub in ("Environment", "Fortifications", "Economy", "Military"):
    (OUTPUT_DIR / _sub).mkdir(parents=True, exist_ok=True)

assert REPO_DIR.exists(), f"Folder {REPO_DIR} belum ada! Jalankan Cell 2 Setup terlebih dahulu."

# ------------------------------------------------------------------------------
# 0. Auto-sync ke Google Drive jika sudah di-mount
# ------------------------------------------------------------------------------
USE_DRIVE = pathlib.Path("/content/drive/MyDrive").exists()
if USE_DRIVE:
    DRIVE_ROOT.mkdir(parents=True, exist_ok=True)
    for _sub in ("Environment", "Fortifications", "Economy", "Military"):
        (DRIVE_OUT / _sub).mkdir(parents=True, exist_ok=True)
    print(f"[Drive] Auto-backup aktif -> {DRIVE_OUT}", flush=True)
else:
    print("[Drive] Tidak di-mount (file tetap aman di /content/AethervaleV2_All_17_GLBs.zip).", flush=True)

# ------------------------------------------------------------------------------
# 1. Ekstrak 9 Konsep Bangunan yang sudah dipoles (dari v2_concepts_9_buildings.zip)
# ------------------------------------------------------------------------------
if False and ZIP_IN.exists():
    with zipfile.ZipFile(ZIP_IN, "r") as zf:
        zf.extractall(CONCEPTS_DIR)
    print(f"[Concepts] Ekstrak {ZIP_IN.name} selesai -> {len(list(CONCEPTS_DIR.glob('*.png')))} gambar siap.", flush=True)

# ------------------------------------------------------------------------------
# 2. Daftar 17 Aset Aethervale 2.0 (10 Bangunan Baru + 7 Hewan BG3 PBR)
# ------------------------------------------------------------------------------
ASSETS = [
    # --- FASE 1: BG3 GEOGRAPHY, BROADLEAF OAK & WILDERNESS LANDMARKS (4) ---
    ("Environment", "bg3_cliff_outcrop_a", 301,
     "dramatic medieval dark fantasy layered mossy limestone cliff rock outcrop formation with jagged strata and moss patches, Baldur's Gate 3 AAA environment rock asset, isometric 3/4 view"),
    ("Environment", "bg3_cliff_arch_rock", 302,
     "massive weathered gray granite natural cliff crag boulder stack with deep cracks and forest moss, Baldur's Gate 3 photorealistic PBR terrain rock asset, isometric 3/4 view"),
    ("Environment", "bg3_ancient_oak_tree", 303,
     "ancient gnarled European medieval oak tree with thick mossy bark trunk, twisted roots, and dense dark-green natural foliage canopy, Baldur's Gate 3 photorealistic 3D tree, 3/4 view"),
    ("Environment", "bg3_ruined_monolith_shrine", 304,
     "overgrown ancient gothic ruined stone shrine altar with broken carved pillars, creeping ivy moss and weathered medieval masonry, Baldur's Gate 3 wilderness landmark, isometric 3/4 view"),

    # --- FASE 2: ERA 0 PIONEER CAMP, MODULAR WALLS, GATES & CONSTRUCTION (6) ---
    ("Fortifications", "bg3_era0_campfire_camp", 305,
     "medieval pioneer survival camp with weathered canvas and hide A-frame tent, stone ring campfire pit, timber rack and wooden supply crates, Baldur's Gate 3 dark fantasy game asset, isometric 3/4 view"),
    ("Fortifications", "bg3_era1_wood_palisade_wall", 306,
     "modular straight segment of medieval sharpened oak log palisade defensive wall with timber walkway platform and cross braces, Age of Empires dark fantasy PBR asset, isometric 3/4 view"),
    ("Fortifications", "bg3_era2_stone_wall_segment", 307,
     "modular straight segment of heavy medieval crenellated gray stone castle curtain wall with stone battlements walkway, weathered mossy masonry, Baldur's Gate 3 AAA architecture, isometric 3/4 view"),
    ("Fortifications", "bg3_era2_stone_gatehouse", 308,
     "fortified medieval arched stone city gatehouse with raised iron portcullis grill, twin flanking stone turrets, wooden walkway, mossy stone masonry, Baldur's Gate 3 AAA asset, isometric 3/4 view"),
    ("Fortifications", "bg3_era2_wall_bastion_tower", 309,
     "sturdy medieval square stone castle corner bastion tower with crenellated parapet battlements and arrow slits, dark weathered stone masonry, Baldur's Gate 3 AAA asset, isometric 3/4 view"),
    ("Fortifications", "bg3_construction_scaffold", 310,
     "medieval wooden building construction site with lashed timber scaffolding poles, stacked cut stone blocks, wooden crane hoist and lumber planks, realistic dark fantasy PBR asset, isometric 3/4 view"),

    # --- FASE 3: REAL ECONOMY PHYSICAL TRADE CARAVAN & MERCHANT SHIP (2) ---
    ("Economy", "bg3_trade_caravan_wagon", 311,
     "medieval wooden four-wheeled merchant trade wagon with weathered canvas canopy cover, iron-rimmed spoked wheels, stacked barrels and cloth sacks, Baldur's Gate 3 PBR prop, 3/4 side view"),
    ("Economy", "bg3_harbor_merchant_cog", 312,
     "medieval European wooden merchant cog sailing ship with dark oak planked hull, central mast, billowing cream canvas square sail and cargo barrels on deck, dark fantasy PBR asset, 3/4 view"),

    # --- FASE 5: TACTICAL WAR UNITS & WALL-BREACHING SIEGE (4) ---
    ("Military", "bg3_unit_footman_knight", 313,
     "photorealistic medieval steel-armored footman knight warrior standing upright in combat stance, fluted plate armor, kite shield, steel broadsword, dark weathered cape, Baldur's Gate 3 character 3D model, full body 3/4 view"),
    ("Military", "bg3_unit_longbow_archer", 314,
     "photorealistic medieval hooded forest ranger archer standing alert holding wooden longbow, weathered leather brigandine armor, arrow quiver on back, dark green cloak, Baldur's Gate 3 character 3D model, full body 3/4 view"),
    ("Military", "bg3_unit_cavalry_knight", 315,
     "photorealistic armored medieval knight mounted on cloth-barded brown warhorse standing proudly, steel lance and heraldic shield, dark fantasy Total War Warhammer style 3D model, full body 3/4 side view"),
    ("Military", "bg3_siege_trebuchet", 316,
     "photorealistic medieval heavy dark-oak timber counterweight trebuchet siege catapult engine with stone counterweight box, throwing arm, iron brackets and rope sling, Total War dark fantasy 3D model, 3/4 view"),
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
        (DRIVE_ROOT / "STATUS_WAVE2.json").write_text(json.dumps(status, indent=2), encoding="utf-8")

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
            print(f"[{idx:02d}/{len(ASSETS)}] SKIP (sudah selesai): {folder}/{name}.glb ({out_glb.stat().st_size / 1e6:.2f} MB)", flush=True)
            continue

        img_path = CONCEPTS_DIR / f"{name}.png"
        t_item = time.time()
        print(f"\n[{idx:02d}/{len(ASSETS)}] Generating {folder}/{name}.glb (Hunyuan3D-2.1 Full PBR)...", flush=True)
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
                f"Total: {done_count}/{len(ASSETS)} | Drive & ZIP terupdate!",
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
print(f"AETHERVALE 2.0 WAVE 2 SELESAI! ({done_count}/{len(ASSETS)} GLB Full PBR) dalam {(time.time() - batch_t0)/60:.1f} menit")
print(f"Download ZIP: {ZIP_OUT} ({ZIP_OUT.stat().st_size / 1e6:.2f} MB)")
if USE_DRIVE:
    print(f"Google Drive Backup: {DRIVE_OUT}")
if fail_list:
    print("Gagal:", fail_list)
print("=" * 66)

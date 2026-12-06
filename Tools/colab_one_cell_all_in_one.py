# ==============================================================================
# AETHERVALE 2.0 — ALL-IN-ONE 1-CELL COLAB PRO FACTORY (10 BUILDINGS + 7 CREATURES)
# Paste seluruh isi file ini ke 1 Code Cell baru di Colab PRO (T4 High-RAM / L4), lalu klik Run!
# - Auto-install Hunyuan3D-2.1 jika disk baru/kosong (skip instan jika sudah terpasang)
# - Generate 17 konsep studio PBR putih bersih di GPU Colab (0 kuota API eksternal!)
# - Generate 17 file .glb Full PBR lokal via 127.0.0.1:7860 (0 Cloudflare timeout!)
# - Normalisasi binary GLB untuk Unity glTFast + otomatis download AethervaleV2_All_17_GLBs.zip!
# ==============================================================================
import glob, os, pathlib, subprocess, sysconfig

_WORK = '/kaggle/working' if pathlib.Path('/kaggle/working').exists() else '/content'
_REPO = f'{_WORK}/Hunyuan3D-2.1'
_has_so = len(glob.glob(f'{_REPO}/hy3dpaint/DifferentiableRenderer/mesh_inpaint_processor*.so')) > 0
_has_esrgan = pathlib.Path(f'{_REPO}/hy3dpaint/ckpt/RealESRGAN_x4plus.pth').exists()

if pathlib.Path(_REPO).exists() and _has_so and _has_esrgan:
    print('=== [STEP 1/3] Hunyuan3D-2.1 SUDAH TERPASANG! Lanjut produksi 17 aset... ===', flush=True)
else:
    print('=== [STEP 1/3] Installing Hunyuan3D-2.1 + PBR Rasterizer (~4 menit)... ===', flush=True)
    os.chdir(_WORK)
    if not pathlib.Path(_REPO).exists():
        subprocess.check_call(['git', 'clone', 'https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1.git', _REPO])
    os.chdir(_REPO)
    subprocess.check_call(['pip', 'install', '-q', '--upgrade', 'ninja', 'pybind11', 'setuptools', 'wheel', 'audioop-lts', 'fastapi', 'pydantic', 'starlette', 'gradio', 'gradio_client'])
    subprocess.check_call([
        'pip', 'install', '-q',
        'transformers==4.46.3', 'diffusers==0.31.0', 'huggingface-hub>=0.25.0,<1.0',
        'accelerate', 'safetensors', 'einops', 'opencv-python', 'imageio', 'scikit-image',
        'rembg', 'onnxruntime', 'trimesh', 'pygltflib', 'xatlas', 'omegaconf', 'pyyaml',
        'pytorch-lightning', 'torchmetrics', 'timm', 'torchdiffeq', 'pymeshlab', 'kornia', 'uvicorn', 'addict'
    ])
    _site = pathlib.Path(sysconfig.get_paths()['purelib'])
    if not (_site / 'basicsr').exists():
        subprocess.check_call(['git', 'clone', '--depth', '1', '-q', 'https://github.com/XPixelGroup/BasicSR.git', '/tmp/BasicSR'])
        subprocess.check_call(['cp', '-r', '/tmp/BasicSR/basicsr', str(_site / 'basicsr')])
        (_site / 'basicsr' / 'version.py').write_text("__version__ = '1.4.2'\n__gitsha__ = 'unknown'\nversion_info = (1, 4, 2)\n")
    if not (_site / 'realesrgan').exists():
        subprocess.check_call(['git', 'clone', '--depth', '1', '-q', 'https://github.com/xinntao/Real-ESRGAN.git', '/tmp/Real-ESRGAN'])
        subprocess.check_call(['cp', '-r', '/tmp/Real-ESRGAN/realesrgan', str(_site / 'realesrgan')])
        (_site / 'realesrgan' / 'version.py').write_text("__version__ = '0.3.0'\n__gitsha__ = 'unknown'\nversion_info = (0, 3, 0)\n")
    os.chdir(f'{_REPO}/hy3dpaint/custom_rasterizer')
    subprocess.check_call(['python3', 'setup.py', 'install'])
    os.chdir(f'{_REPO}/hy3dpaint/DifferentiableRenderer')
    _ext = sysconfig.get_config_var('EXT_SUFFIX')
    _inc = subprocess.check_output(['python3', '-m', 'pybind11', '--includes']).decode().strip()
    subprocess.check_call(f'c++ -O3 -Wall -shared -std=c++11 -fPIC {_inc} mesh_inpaint_processor.cpp -o mesh_inpaint_processor{_ext}', shell=True)
    os.chdir(_REPO)
    _mu = pathlib.Path('hy3dpaint/DifferentiableRenderer/mesh_utils.py')
    if _mu.exists():
        _txt = _mu.read_text()
        if 'HAS_BPY' not in _txt:
            _txt = _txt.replace('import bpy', 'try:\n    import bpy\n    HAS_BPY = True\nexcept ImportError:\n    HAS_BPY = False')
            _mu.write_text(_txt)
    _ckpt = pathlib.Path('hy3dpaint/ckpt')
    _ckpt.mkdir(parents=True, exist_ok=True)
    _esrgan = _ckpt / 'RealESRGAN_x4plus.pth'
    if not _esrgan.exists():
        subprocess.check_call(['wget', '-q', 'https://github.com/xinntao/Real-ESRGAN/releases/download/v0.1.0/RealESRGAN_x4plus.pth', '-O', str(_esrgan)])
    print('=== [STEP 1/3] SETUP SELESAI 100%! Lanjut ke produksi 17 aset... ===', flush=True)


# ==============================================================================
# AETHERVALE 2.0 — ZERO-TIMEOUT COLAB PRO BATCH FACTORY (10 BUILDINGS + 7 CREATURES)
# Paste langsung ke 1 Code Cell baru di Colab PRO yang sudah ada /content/Hunyuan3D-2.1!
# Sebelum Run: Upload 'v2_concepts_9_buildings.zip' ke sidebar Files (/content/) di Colab.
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

import torch
from PIL import Image

WORK_ROOT = pathlib.Path("/content")
REPO_DIR = WORK_ROOT / "Hunyuan3D-2.1"
CONCEPTS_DIR = WORK_ROOT / "AethervaleV2_Concepts"
OUTPUT_DIR = WORK_ROOT / "AethervaleV2_GLBs"
DRIVE_ROOT = pathlib.Path("/content/drive/MyDrive/AethervaleV2_Colab")
DRIVE_ZIP_IN = DRIVE_ROOT / "v2_concepts_9_buildings.zip"
DRIVE_ZIP_OUT = DRIVE_ROOT / "AethervaleV2_All_17_GLBs.zip"
ZIP_IN = DRIVE_ZIP_IN if DRIVE_ZIP_IN.exists() else (WORK_ROOT / "v2_concepts_9_buildings.zip")
ZIP_OUT = WORK_ROOT / "AethervaleV2_All_17_GLBs.zip"
DRIVE_OUT = DRIVE_ROOT / "GLBs"

CONCEPTS_DIR.mkdir(parents=True, exist_ok=True)
(OUTPUT_DIR / "Buildings").mkdir(parents=True, exist_ok=True)
(OUTPUT_DIR / "Creatures").mkdir(parents=True, exist_ok=True)

assert REPO_DIR.exists(), f"Folder {REPO_DIR} belum ada! Jalankan Cell 1 Setup terlebih dahulu."

# ------------------------------------------------------------------------------
# 0. Opsional: Auto-sync ke Google Drive jika sudah di-mount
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
else:
    print(f"[INFO] {ZIP_IN} tidak ditemukan di /content/ — akan generate konsep yang belum ada langsung di GPU!", flush=True)

# ------------------------------------------------------------------------------
# 2. Daftar 17 Aset Aethervale 2.0 (10 Bangunan Baru + 7 Hewan BG3 PBR)
# ------------------------------------------------------------------------------
ASSETS = [
    # --- 10 BANGUNAN BARU (9 sudah ada di zip, bg3_mine_quarry di-generate di GPU) ---
    ("Buildings", "bg3_citadel_keep", 101,
     "massive medieval gothic stone citadel keep fortress with twin flanking turrets, arched oak iron gate, mossy dark slate roofs, Baldur's Gate 3 AAA dark fantasy architecture, isometric three-quarter view"),
    ("Buildings", "bg3_guild_tavern", 102,
     "medieval European two-story dark-timber and stone guild tavern inn with hanging wrought-iron sign, warm shuttered windows, mossy weathered clay tile roof, stone chimney, Baldur's Gate 3 AAA dark fantasy, isometric three-quarter view"),
    ("Buildings", "bg3_blacksmith_forge", 103,
     "medieval stone blacksmith forge workshop with heavy brick chimney, open timber awning over anvil and glowing hearth furnace, oak barrels, dark slate roof, Baldur's Gate 3 dark fantasy PBR, isometric three-quarter view"),
    ("Buildings", "bg3_windmill_tower", 104,
     "tall rustic medieval cylindrical stone windmill tower with dark conical wooden roof and protruding oak axle hub on upper front wall, NO sails NO blades, mossy masonry, Baldur's Gate 3 AAA dark fantasy, isometric three-quarter view"),
    ("Buildings", "bg3_watchtower_v2", 105,
     "tall medieval weathered gray stone watchtower bastion with wooden battlements hoarding, steep dark slate conical roof, arrow slits, heavy oak door, Baldur's Gate 3 AAA dark fantasy, isometric three-quarter view"),
    ("Buildings", "bg3_grand_barn", 106,
     "large medieval dark-oak timber and stone farm barn with steep pitched shingled roof, hay loft doors, attached cylindrical stone grain silo tower, Baldur's Gate 3 dark fantasy architecture, isometric three-quarter view"),
    ("Buildings", "bg3_merchant_townhouse", 107,
     "medieval European half-timbered merchant townhouse with stone ground floor, overhanging upper timber story, steep mossy slate roof, leaded glass windows, Baldur's Gate 3 AAA dark fantasy, isometric three-quarter view"),
    ("Buildings", "bg3_garrison_barracks", 108,
     "sturdy medieval stone garrison barracks hall with crenellated watch turret, arched sally-port entrance, weathered slate roof, medieval shields, Baldur's Gate 3 AAA dark fantasy, isometric three-quarter view"),
    ("Buildings", "bg3_market_stall", 109,
     "medieval wooden merchant market stall booth with weathered burgundy striped canvas canopy, oak counter displaying bread loaves sacks crates and pottery jugs, Baldur's Gate 3 dark fantasy prop, isometric three-quarter view"),
    ("Buildings", "bg3_mine_quarry", 110,
     "medieval mountain mine shaft entrance built into dark jagged granite rock face with heavy rough-hewn oak support beams, iron lantern, wooden ore minecart on rails, pickaxes, Baldur's Gate 3 dark fantasy game asset, isometric three-quarter view"),

    # --- 7 HEWAN & TERNAK BG3 PHOTOREALISTIC PBR ---
    ("Creatures", "bg3_creature_gryphon", 201,
     "photorealistic dark fantasy feathered gryphon standing proudly on all four legs, majestic golden eagle head and folded feathered wings, muscular tawny lion body, sharp talons, Baldur's Gate 3 AAA creature model, full body three-quarter side view"),
    ("Creatures", "bg3_creature_stag", 202,
     "photorealistic wild European forest red stag deer standing gracefully on four legs, large branching antlers, rich brown winter fur coat, Baldur's Gate 3 AAA realistic wildlife 3D model, full body three-quarter side view"),
    ("Creatures", "bg3_creature_wolf", 203,
     "photorealistic gray-brown timber forest wolf standing alert on all four legs, thick layered fur pelt, bushy tail, amber eyes, Baldur's Gate 3 AAA realistic wildlife 3D model, full body three-quarter side view"),
    ("Creatures", "bg3_creature_sheep", 204,
     "photorealistic medieval highland woolly farm sheep standing on all four hooves, thick textured cream-beige curly wool fleece, dark weathered face and legs, Baldur's Gate 3 realistic livestock 3D model, full body three-quarter side view"),
    ("Creatures", "bg3_creature_cow", 205,
     "photorealistic rustic shaggy brown Scottish highland medieval farm ox cow standing on four legs, curved pale horns, thick weathered reddish-brown coat, Baldur's Gate 3 realistic livestock 3D model, full body three-quarter side view"),
    ("Creatures", "bg3_creature_tortoise", 206,
     "photorealistic ancient giant fantasy mossy tortoise standing on four sturdy clawed legs, weathered stone-like cracked shell covered with green moss patches and faint pale-blue carved runes, Baldur's Gate 3 creature 3D model, three-quarter view"),
    ("Creatures", "bg3_creature_horse", 207,
     "photorealistic medieval bay brown warhorse standing calmly on all four hooves, detailed dark leather medieval saddle, bridle and woven saddlebag, flowing dark mane and tail, Baldur's Gate 3 AAA 3D game model, full body three-quarter side view"),
]

# ------------------------------------------------------------------------------
# 3. Generate Konsep Gambar yang Belum Ada (bg3_mine_quarry + 7 Hewan BG3) di T4 GPU
#    (100% lokal di Colab GPU — ZERO kuota API eksternal!)
# ------------------------------------------------------------------------------
missing_concepts = [a for a in ASSETS if not (CONCEPTS_DIR / f"{a[1]}.png").exists()]
if missing_concepts:
    print(f"\n[Concepts] Men-generate {len(missing_concepts)} konsep studio PBR di GPU Colab...", flush=True)
    from diffusers import StableDiffusionXLPipeline, EulerDiscreteScheduler
    from rembg import remove as rembg_remove

    pipe = None
    for model_id, steps, cfg, img_sz in [
        ("SG161222/RealVisXL_V4.0_Lightning", 6, 1.8, 1024),
        ("stabilityai/sdxl-turbo", 4, 0.0, 768),
    ]:
        try:
            print(f"[Concepts] Loading {model_id}...", flush=True)
            pipe = StableDiffusionXLPipeline.from_pretrained(
                model_id,
                torch_dtype=torch.float16,
                variant="fp16" if "turbo" in model_id else None,
                use_safetensors=True,
            ).to("cuda")
            pipe.enable_vae_slicing()
            if "Lightning" in model_id:
                pipe.scheduler = EulerDiscreteScheduler.from_config(
                    pipe.scheduler.config, timestep_spacing="trailing"
                )
            pipe.set_progress_bar_config(disable=True)
            gen_steps, gen_cfg, gen_sz = steps, cfg, img_sz
            break
        except Exception as e:
            print(f"[Concepts] Fallback karena gagal load {model_id}: {e}", flush=True)

    assert pipe is not None, "Gagal memuat model SDXL di Colab!"

    neg_prompt = (
        "pedestal, baseplate, diorama, grass floor, dirt ground, shadow on floor, "
        "scenery background, sky, trees behind, text, watermark, cartoon, anime, low poly, cropped, cut off"
    )

    for folder, name, seed, prompt in missing_concepts:
        full_prompt = (
            f"{prompt}, single isolated complete 3D game asset centered with generous margin, "
            "solid pure white #FFFFFF studio background, floating cleanly with NO ground base NO pedestal NO floor shadow, "
            "even soft neutral studio lighting, sharp photorealistic PBR materials, unreal engine 5 studio render"
        )
        item_neg = neg_prompt + (", windmill sails, windmill blades, wooden blades, rotor wings, propeller" if name == "bg3_windmill_tower" else "")
        gen = torch.Generator(device="cuda").manual_seed(seed * 77 + 13)
        raw_img = pipe(
            prompt=full_prompt,
            negative_prompt=item_neg if gen_cfg > 0 else None,
            num_inference_steps=gen_steps,
            guidance_scale=gen_cfg,
            width=gen_sz,
            height=gen_sz,
            generator=gen,
        ).images[0]

        # Bersihkan latar belakang via rembg -> tempel ke kanvas putih murni 1024x1024 dengan margin 9%
        rgba = rembg_remove(raw_img).convert("RGBA")
        alpha = rgba.getchannel("A")
        bbox = alpha.point(lambda p: 255 if p > 22 else 0).getbbox()
        if bbox:
            rgba = rgba.crop(bbox)
        w, h = rgba.size
        inner = int(1024 * 0.82)
        sc = min(inner / max(1, w), inner / max(1, h))
        nw, nh = max(1, int(round(w * sc))), max(1, int(round(h * sc)))
        rgba = rgba.resize((nw, nh), Image.Resampling.LANCZOS)
        canvas = Image.new("RGB", (1024, 1024), (255, 255, 255))
        canvas.paste(rgba, ((1024 - nw) // 2, (1024 - nh) // 2), rgba)
        out_png = CONCEPTS_DIR / f"{name}.png"
        canvas.save(out_png, "PNG", optimize=True)
        print(f"  [Concept OK] {name}.png", flush=True)

    # Bebaskan VRAM 100% sebelum Hunyuan3D-2.1 dimulai!
    del pipe
    gc.collect()
    torch.cuda.empty_cache()
    print("[Concepts] Semua 17 konsep siap & VRAM dibersihkan!\n", flush=True)
else:
    print("[Concepts] Semua 17 konsep sudah tersedia di disk!\n", flush=True)

# ------------------------------------------------------------------------------
# 4. Fungsi Normalisasi GLB untuk Unity glTFast (Binary bufferViews + exact MIME)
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

def update_output_zip():
    with zipfile.ZipFile(ZIP_OUT, "w", zipfile.ZIP_DEFLATED) as zf:
        for glb in sorted(OUTPUT_DIR.rglob("*.glb")):
            zf.write(glb, arcname=str(glb.relative_to(OUTPUT_DIR)).replace("\\", "/"))
    if USE_DRIVE and ZIP_OUT.exists():
        shutil.copy2(ZIP_OUT, DRIVE_ZIP_OUT)

# ------------------------------------------------------------------------------
# 5. Pastikan Patch Low-VRAM Ping-Pong Aktif & Jalankan Server Lokal (127.0.0.1:7860)
#    (TANPA Cloudflare Tunnel -> ZERO Timeout 300 detik!)
# ------------------------------------------------------------------------------
os.chdir(REPO_DIR)
os.environ["PYTORCH_CUDA_ALLOC_CONF"] = "expandable_segments:True"

ga = REPO_DIR / "gradio_app.py"
if "_vram_mode" not in ga.read_text():
    subprocess.run(["git", "checkout", "--", "gradio_app.py", "hy3dpaint/utils/image_super_utils.py"], check=False)
    code = ga.read_text()
    helper = '''def _vram_mode(stage):
    import gc
    if stage != 'shape' and 'i23d_worker' in globals() and i23d_worker is not None:
        i23d_worker.to('cpu')
    if stage != 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:
        mv = tex_pipeline.models.get('multiview_model')
        if mv is not None:
            mv.pipeline.to('cpu')
            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cpu')
    gc.collect()
    torch.cuda.empty_cache()
    if stage == 'shape' and 'i23d_worker' in globals() and i23d_worker is not None:
        i23d_worker.to('cuda')
    elif stage == 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:
        mv = tex_pipeline.models.get('multiview_model')
        if mv is not None:
            mv.pipeline.to('cuda')
            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cuda')

'''
    code = code.replace("@spaces.GPU(duration=60)\ndef _gen_shape(", helper + "@spaces.GPU(duration=60)\ndef _gen_shape(")
    code = code.replace("    outputs = i23d_worker(", '    _vram_mode("shape")\n    outputs = i23d_worker(')
    code = code.replace("    time_meta['shape generation'] = time.time() - start_time", "    _vram_mode('none')\n    time_meta['shape generation'] = time.time() - start_time")
    code = code.replace("    path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)", '    _vram_mode("tex")\n    path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)\n    _vram_mode("none")')
    code = code.replace("conf = Hunyuan3DPaintConfig(max_num_view=8, resolution=768)", "conf = Hunyuan3DPaintConfig(max_num_view=6, resolution=512); conf.texture_size = 2048")
    code = code.replace("tex_pipeline = Hunyuan3DPaintPipeline(conf)", 'tex_pipeline = Hunyuan3DPaintPipeline(conf)\n            _vram_mode("none")')
    code = code.replace("    if args.low_vram_mode:\n        torch.cuda.empty_cache()", '    if args.low_vram_mode:\n        _vram_mode("none")')
    ga.write_text(code)

isu = REPO_DIR / "hy3dpaint/utils/image_super_utils.py"
if isu.exists() and "tile=0," in isu.read_text():
    isu.write_text(isu.read_text().replace("tile=0,", "tile=256,"))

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
                    print(f"[Server] SIAP dalam {time.time() - t0:.0f} detik! (ZERO Cloudflare timeout)", flush=True)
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
# 6. Jalankan Antrean 17 Aset PBR (100% Resumable + Auto-Zip tiap aset selesai!)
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

        # Resumable: cek output lokal atau Google Drive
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
            update_output_zip()
            done_count += 1
            print(
                f"  -> OK! {out_glb.name} ({out_glb.stat().st_size / 1e6:.2f} MB) dalam {time.time() - t_item:.0f}s | "
                f"Total: {done_count}/17 | ZIP terupdate!",
                flush=True,
            )
        except Exception as e:
            fail_list.append((f"{folder}/{name}", str(e)))
            print(f"  -> [ERROR] {folder}/{name}: {e}", flush=True)
            if server_proc.poll() is not None:
                print("  -> Restarting local server...", flush=True)
                server_proc = start_local_hy3d_server()
                client = Client("http://127.0.0.1:7860")
finally:
    update_output_zip()
    if server_proc.poll() is None:
        server_proc.terminate()

print("\n" + "=" * 66)
print(f"AETHERVALE 2.0 BATCH SELESAI! ({done_count}/17 GLB Full PBR) dalam {(time.time() - batch_t0)/60:.1f} menit")
print(f"Download ZIP: {ZIP_OUT} ({ZIP_OUT.stat().st_size / 1e6:.2f} MB)")
if USE_DRIVE:
    print(f"Google Drive Backup: {DRIVE_OUT}")
if fail_list:
    print("Gagal:", fail_list)
print("Ekstrak isi ZIP ke: My project/Assets/Art/AethervaleV2/ lalu klik 'Aethervale -> Build Aethervale 2.0 (Full BG3 Edition)' di Unity!")
print("=" * 66)


# Auto-download ZIP ke PC saat semua selesai!
try:
    from google.colab import files as _colab_files
    if ZIP_OUT.exists():
        print(f"Mengunduh {ZIP_OUT.name} otomatis ke folder Downloads PC Anda...", flush=True)
        _colab_files.download(str(ZIP_OUT))
except Exception as _dl_err:
    print("Unduh manual dari sidebar Files -> klik kanan AethervaleV2_All_17_GLBs.zip -> Download:", _dl_err)

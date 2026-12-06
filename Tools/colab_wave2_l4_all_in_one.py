# -*- coding: utf-8 -*-
"""
Aethervale 2.0 — Wave 2 Full-PBR 3D Factory (Google Colab PRO L4 22.5GB VRAM, Python 3.13)
Paste seluruh file ini ke 1 cell di Google Colab PRO (Runtime: L4 GPU) lalu klik Run.

Fitur teruji (identik pola sukses Wave 1 17/17 GLB Zero-OOM):
1. Recovery cerdas dari /content/Hunyuan3D-2.1 (termasuk jika clone/setup sel sebelumnya terhenti):
   - Cek & install basicsr (patch functional_tensor -> functional), realesrgan, custom_rasterizer,
     mesh_inpaint_processor*.so, RealESRGAN_x4plus.pth
   - Patch HAS_BPY di hy3dpaint/DifferentiableRenderer/mesh_utils.py
   - Pin transformers==4.46.3, diffusers==0.31.0, huggingface-hub>=0.25.0,<1.0
2. Generate 16 studio white-background concept images via SDXL di CHILD SUBPROCESS terpisah
   (menjamin 100% GPU VRAM kembali bebas / 0 MiB sebelum memuat Hunyuan3D-2.1).
3. Patch 7/7 _vram_mode ping-pong CPU<->CUDA offload di gradio_app.py + tile=256 di image_super_utils.py,
   lalu jalankan server lokal 127.0.0.1:7860.
4. Generate 16 Full-PBR GLB (Albedo, Roughness, Metallic, Normal) via /generation_all,
   normalisasi dataURI -> binary bufferView untuk Unity glTFast (resumable + auto-restart on OOM).
5. Incremental ZIP ke /content/AethervaleV2_Wave2_All_16_GLBs.zip, backup ke Google Drive jika ter-mount,
   dan trigger google.colab.files.download() otomatis di akhir.
"""

import os
import sys
import time
import json
import glob
import struct
import base64
import shutil
import zipfile
import pathlib
import sysconfig
import urllib.request
import subprocess

REPO_DIR = pathlib.Path("/content/Hunyuan3D-2.1")
CONCEPT_DIR = pathlib.Path("/content/wave2_concepts")
FINAL_GLB_DIR = pathlib.Path("/content/wave2_final_glbs/Wave2_Buildings")
ZIP_PATH = pathlib.Path("/content/AethervaleV2_Wave2_All_16_GLBs.zip")
DRIVE_BACKUP_DIR = pathlib.Path("/content/drive/MyDrive/AethervaleV2_Colab/Wave2_GLBs")
DRIVE_CONCEPT_DIR = pathlib.Path("/content/drive/MyDrive/AethervaleV2_Colab/Wave2_Concepts")

WAVE2_ASSETS = [
    ("bg3_stone_wall_segment", 201, "Baldur's Gate 3 style medieval fortress stone curtain wall segment with crenelated battlements, timber walkway, weathered ashlar limestone blocks, isolated on pure solid white studio background, isometric 3/4 architectural render, sharp edges, no ground plane, no shadows"),
    ("bg3_stone_wall_bastion", 202, "Baldur's Gate 3 style octagonal medieval stone corner bastion tower with battlement parapet, arrow slits, heavy weathered limestone masonry, isolated on pure solid white studio background, isometric 3/4 view, clean silhouette, no ground"),
    ("bg3_stone_gatehouse", 203, "Baldur's Gate 3 style medieval fortified stone gatehouse with arched iron portcullis, twin flanking turrets, timber doors, dark slate roofs, isolated on pure solid white studio background, isometric 3/4 game asset render"),
    ("bg3_wood_palisade_wall", 204, "Baldur's Gate 3 style early frontier sharpened wooden log palisade wall segment bound with rope and timber crossbeams, weathered oak logs, isolated on pure solid white studio background, isometric 3/4 architectural asset"),
    ("bg3_nomad_tent", 205, "Baldur's Gate 3 style medieval leather and woven canvas nomad pavilion tent with wooden poles, bedroll, crate supplies, warm earth tones, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_campfire_hub", 206, "Baldur's Gate 3 style medieval adventurer stone hearth campfire ring with iron cooking pot tripod, stacked firewood logs, wooden bench, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_woodcutter_camp", 207, "Baldur's Gate 3 style medieval lumberjack chopping block tent camp with stacked timber logs, sawbench, bronze axe, leather tarp roof, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_hunter_lodge", 208, "Baldur's Gate 3 style rustic timber and thatch medieval trapper hunter lodge with antler rack, wooden porch, curing skins, isolated on pure solid white studio background, isometric 3/4 architectural render"),
    ("bg3_stone_dock_pier", 209, "Baldur's Gate 3 style weathered oak and stone harbor dock pier with mooring bollards, coiled rope, wooden crane, cargo barrels, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_merchant_cog_ship", 210, "Baldur's Gate 3 style medieval wooden merchant cog sailing ship with furled cream linen sail, oak hull planks, deck crates, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_caravan_wagon", 211, "Baldur's Gate 3 style medieval covered merchant trade wagon with spoked wooden wheels, weathered canvas canopy, strapped chests, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_guild_bank_hall", 212, "Baldur's Gate 3 style opulent medieval stone and half-timber guild bank treasury hall with brass lantern, arched oak doors, slate gable roof, isolated on pure solid white studio background, isometric 3/4 architectural render"),
    ("bg3_ancient_gnarled_oak", 213, "Baldur's Gate 3 style ancient gnarled temperate oak tree with thick mossy roots, twisting dark bark trunk, lush layered emerald green leaf canopy, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_cavern_crystal_outcrop", 214, "Baldur's Gate 3 Underdark style cluster of glowing bioluminescent cyan-indigo quartz crystals emerging from dark basalt slate rock formation, isolated on pure solid white studio background, isometric 3/4 game asset"),
    ("bg3_underground_dwarven_gate", 215, "Baldur's Gate 3 Underdark style monumental carved stone dwarven cavern elevator archway with runic pillars, bronze chains, lantern sconces, isolated on pure solid white studio background, isometric 3/4 architectural asset"),
    ("bg3_siege_trebuchet", 216, "Baldur's Gate 3 style medieval heavy timber counterweight siege trebuchet with iron fittings, rope sling, stone counterweight box, isolated on pure solid white studio background, isometric 3/4 game asset"),
]


def run_cmd(cmd, cwd=None, check=True):
    print(f"[CMD] {cmd}", flush=True)
    proc = subprocess.run(cmd, shell=True, cwd=str(cwd) if cwd else None)
    if check and proc.returncode != 0:
        raise RuntimeError(f"Command gagal ({proc.returncode}): {cmd}")
    return proc.returncode


def check_gpu_and_env():
    import torch
    if not torch.cuda.is_available():
        raise RuntimeError("CUDA GPU tidak terdeteksi! Pastikan Runtime Colab = GPU L4.")
    name = torch.cuda.get_device_name(0)
    free_b, total_b = torch.cuda.mem_get_info(0)
    print(f"[GPU] {name} | Free {free_b // (1024**2)} MiB / Total {total_b // (1024**2)} MiB | Py {sys.version.split()[0]}", flush=True)


def ensure_hunyuan_ready():
    print("\n=== [1/5] Memeriksa & memulihkan instalasi Hunyuan3D-2.1 (Python 3.13 Full PBR) ===", flush=True)
    if not (REPO_DIR / "gradio_app.py").exists():
        if REPO_DIR.exists():
            print("[Setup] Folder Hunyuan3D-2.1 tidak lengkap, membersihkan lalu clone ulang...", flush=True)
            shutil.rmtree(REPO_DIR, ignore_errors=True)
        run_cmd(f"git clone --depth 1 https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1.git {REPO_DIR}")

    run_cmd(
        "pip install -q --upgrade ninja pybind11 setuptools wheel audioop-lts fastapi pydantic starlette gradio gradio_client"
    )
    run_cmd(
        "pip install -q "
        "\"transformers==4.46.3\" \"diffusers==0.31.0\" \"huggingface-hub>=0.25.0,<1.0\" "
        "accelerate safetensors trimesh pygltflib xatlas omegaconf pyyaml kornia uvicorn addict "
        "einops opencv-python imageio scikit-image rembg onnxruntime pymeshlab "
        "pytorch-lightning torchmetrics timm torchdiffeq"
    )

    site_dir = pathlib.Path(sysconfig.get_paths()["purelib"])
    if not (site_dir / "basicsr" / "__init__.py").exists():
        print("[Setup] Memasang BasicSR langsung ke site-packages (Python 3.13 clean)...", flush=True)
        shutil.rmtree("/tmp/BasicSR", ignore_errors=True)
        run_cmd("git clone --depth 1 -q https://github.com/XPixelGroup/BasicSR.git /tmp/BasicSR")
        shutil.rmtree(site_dir / "basicsr", ignore_errors=True)
        shutil.copytree("/tmp/BasicSR/basicsr", site_dir / "basicsr")
        (site_dir / "basicsr" / "version.py").write_text(
            "__version__ = '1.4.2'\n__gitsha__ = 'unknown'\nversion_info = (1, 4, 2)\n",
            encoding="utf-8",
        )
    deg = site_dir / "basicsr" / "data" / "degradations.py"
    if deg.exists():
        txt = deg.read_text(encoding="utf-8", errors="ignore")
        if "functional_tensor" in txt:
            deg.write_text(
                txt.replace(
                    "from torchvision.transforms.functional_tensor import rgb_to_grayscale",
                    "from torchvision.transforms.functional import rgb_to_grayscale",
                ),
                encoding="utf-8",
            )
            print(f"[Patch] basicsr/data/degradations.py diperbaiki di {deg}", flush=True)

    if not (site_dir / "realesrgan" / "__init__.py").exists():
        print("[Setup] Memasang Real-ESRGAN langsung ke site-packages...", flush=True)
        shutil.rmtree("/tmp/Real-ESRGAN", ignore_errors=True)
        run_cmd("git clone --depth 1 -q https://github.com/xinntao/Real-ESRGAN.git /tmp/Real-ESRGAN")
        shutil.rmtree(site_dir / "realesrgan", ignore_errors=True)
        shutil.copytree("/tmp/Real-ESRGAN/realesrgan", site_dir / "realesrgan")
        (site_dir / "realesrgan" / "version.py").write_text(
            "__version__ = '0.3.0'\n__gitsha__ = 'unknown'\nversion_info = (0, 3, 0)\n",
            encoding="utf-8",
        )

    try:
        import custom_rasterizer  # noqa: F401
        print("[OK] custom_rasterizer sudah terpasang.", flush=True)
    except Exception:
        cr_dir = REPO_DIR / "hy3dpaint" / "custom_rasterizer"
        if cr_dir.exists():
            print("[Build] Memasang custom_rasterizer...", flush=True)
            run_cmd("python3 setup.py install", cwd=cr_dir)

    dr_dir = REPO_DIR / "hy3dpaint" / "DifferentiableRenderer"
    ext_suffix = sysconfig.get_config_var("EXT_SUFFIX") or ".so"
    target_so = dr_dir / f"mesh_inpaint_processor{ext_suffix}"
    if not target_so.exists():
        print(f"[Build] Kompilasi {target_so.name} via c++ + pybind11...", flush=True)
        inc = subprocess.check_output(["python3", "-m", "pybind11", "--includes"]).decode().strip()
        run_cmd(
            f"c++ -O3 -Wall -shared -std=c++11 -fPIC {inc} mesh_inpaint_processor.cpp -o {target_so.name}",
            cwd=dr_dir,
        )
    print(f"[OK] {target_so.name} siap.", flush=True)

    mu = dr_dir / "mesh_utils.py"
    if mu.exists():
        txt = mu.read_text(encoding="utf-8")
        if "HAS_BPY" not in txt:
            txt = txt.replace(
                "import bpy",
                "try:\n    import bpy\n    HAS_BPY = True\nexcept ImportError:\n    bpy = None\n    HAS_BPY = False",
            )
            mu.write_text(txt, encoding="utf-8")
            print("[Patch] HAS_BPY ditambahkan ke mesh_utils.py", flush=True)

    ckpt_dir = REPO_DIR / "hy3dpaint" / "ckpt"
    ckpt_dir.mkdir(parents=True, exist_ok=True)
    esrgan = ckpt_dir / "RealESRGAN_x4plus.pth"
    if not esrgan.exists() or esrgan.stat().st_size < 10_000_000:
        print("[Download] Mengunduh RealESRGAN_x4plus.pth...", flush=True)
        run_cmd(
            f"wget -q -O {esrgan} "
            "https://github.com/xinntao/Real-ESRGAN/releases/download/v0.1.0/RealESRGAN_x4plus.pth"
        )
    else:
        print(f"[OK] RealESRGAN_x4plus.pth ({esrgan.stat().st_size // (1024**2)} MB)", flush=True)

    print("[Self-Test] Memverifikasi modul PBR tex_pipeline...", flush=True)
    selftest_cmd = (
        "python3 -c \""
        "import sys; "
        f"sys.path[:0]=['{REPO_DIR}','{REPO_DIR}/hy3dpaint','{REPO_DIR}/hy3dshape']; "
        "import xatlas, omegaconf, yaml, kornia, basicsr, realesrgan, custom_rasterizer; "
        "from DifferentiableRenderer import mesh_inpaint_processor; "
        "from textureGenPipeline import Hunyuan3DPaintPipeline, Hunyuan3DPaintConfig; "
        "print('[Self-Test OK] tex_pipeline (Full PBR) 100% SIAP!')\""
    )
    run_cmd(selftest_cmd)


def generate_missing_concepts_subprocess():
    print("\n=== [2/5] Menyiapkan 16 gambar konsep Wave 2 (Subprocess Terisolasi) ===", flush=True)
    CONCEPT_DIR.mkdir(parents=True, exist_ok=True)
    use_drive = pathlib.Path("/content/drive/MyDrive").exists()
    if use_drive:
        DRIVE_CONCEPT_DIR.mkdir(parents=True, exist_ok=True)
        for name, _, _ in WAVE2_ASSETS:
            local_png = CONCEPT_DIR / f"{name}.png"
            drive_png = DRIVE_CONCEPT_DIR / f"{name}.png"
            if not local_png.exists() and drive_png.exists() and drive_png.stat().st_size > 10_000:
                shutil.copy2(drive_png, local_png)

    missing = [(name, seed, prompt) for name, seed, prompt in WAVE2_ASSETS if not (CONCEPT_DIR / f"{name}.png").exists()]
    if not missing:
        print("[Concepts] Semua 16 konsep Wave 2 sudah ada di disk/Drive.", flush=True)
        return

    worker = pathlib.Path("/content/_gen_wave2_concepts.py")
    payload = [
        {"name": n, "seed": s, "prompt": p, "out": str(CONCEPT_DIR / f"{n}.png")}
        for n, s, p in missing
    ]
    pathlib.Path("/content/_wave2_jobs.json").write_text(json.dumps(payload), encoding="utf-8")

    worker_code = '''import json, torch
from diffusers import StableDiffusionXLPipeline
jobs = json.load(open("/content/_wave2_jobs.json"))
print(f"[ConceptWorker] Loading SDXL-Base-1.0 (1024x1024, 28 steps) for {len(jobs)} assets on L4 GPU...", flush=True)
pipe = StableDiffusionXLPipeline.from_pretrained(
    "stabilityai/stable-diffusion-xl-base-1.0",
    torch_dtype=torch.float16,
    variant="fp16",
    use_safetensors=True,
).to("cuda")
pipe.enable_vae_slicing()
pipe.enable_attention_slicing()
for i, j in enumerate(jobs, 1):
    print(f"  [{i}/{len(jobs)}] Rendering 1024px AAA concept {j['name']}...", flush=True)
    gen = torch.Generator(device="cuda").manual_seed(int(j["seed"]))
    img = pipe(
        prompt=j["prompt"] + ", ultra detailed PBR game asset, Baldur's Gate 3 art direction, crisp silhouette, studio lighting",
        negative_prompt="blurry, lowpoly, cartoon, text, watermark, frame, dark background, ground plane, cast shadow, human, cropped, cut off",
        num_inference_steps=28,
        guidance_scale=7.5,
        width=1024,
        height=1024,
        generator=gen,
    ).images[0]
    img.save(j["out"])
print("[ConceptWorker] Selesai 1024px SDXL-Base, proses keluar & 100% GPU VRAM bebas!", flush=True)
'''
    worker.write_text(worker_code, encoding="utf-8")
    run_cmd("python3 -u /content/_gen_wave2_concepts.py")
    if use_drive:
        for name, _, _ in WAVE2_ASSETS:
            local_png = CONCEPT_DIR / f"{name}.png"
            if local_png.exists():
                shutil.copy2(local_png, DRIVE_CONCEPT_DIR / f"{name}.png")
        print(f"[Drive] Semua konsep dibackup -> {DRIVE_CONCEPT_DIR}", flush=True)
    import torch
    torch.cuda.empty_cache()
    check_gpu_and_env()


def apply_7_vram_patches():
    print("\n=== [3/5] Menerapkan 7/7 Low-VRAM Ping-Pong + Tile=256 Patches ===", flush=True)
    os.environ["PYTORCH_CUDA_ALLOC_CONF"] = "expandable_segments:True"
    subprocess.run(["git", "-C", str(REPO_DIR), "checkout", "--", "gradio_app.py", "hy3dpaint/utils/image_super_utils.py"], check=False)

    ga = REPO_DIR / "gradio_app.py"
    code = ga.read_text(encoding="utf-8")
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
    ga.write_text(code, encoding="utf-8")

    isu = REPO_DIR / "hy3dpaint" / "utils" / "image_super_utils.py"
    if isu.exists():
        isu_txt = isu.read_text(encoding="utf-8")
        if "tile=0," in isu_txt:
            isu.write_text(isu_txt.replace("tile=0,", "tile=256,"), encoding="utf-8")

    vram_check = subprocess.check_output(
        ["nvidia-smi", "--query-gpu=name,memory.used,memory.total", "--format=csv,noheader"]
    ).decode().strip()
    print(f"[GPU] {vram_check} | Low-VRAM patches applied: {applied}/{len(patches)}", flush=True)


def start_hunyuan_local_server():
    print("\n=== [4/5] Memulai Hunyuan3D-2.1 Lokal di http://127.0.0.1:7860 ===", flush=True)
    subprocess.run(["pkill", "-f", "gradio_app.py"], check=False)
    time.sleep(2)
    log_path = pathlib.Path("/content/hunyuan_wave2_server.log")
    env = os.environ.copy()
    env["PYTHONPATH"] = f"{REPO_DIR}:{REPO_DIR / 'hy3dshape'}:{REPO_DIR / 'hy3dpaint'}:" + env.get("PYTHONPATH", "")
    log_f = open(log_path, "w", encoding="utf-8")
    proc = subprocess.Popen(
        [
            sys.executable, "gradio_app.py",
            "--model_path", "tencent/Hunyuan3D-2.1",
            "--subfolder", "hunyuan3d-dit-v2-1",
            "--texgen_model_path", "tencent/Hunyuan3D-2.1",
            "--port", "7860",
            "--low_vram_mode",
        ],
        cwd=str(REPO_DIR),
        env=env,
        stdout=log_f,
        stderr=subprocess.STDOUT,
    )
    t0 = time.time()
    while time.time() - t0 < 480:
        if proc.poll() is not None:
            print(log_path.read_text(encoding="utf-8", errors="ignore")[-2000:], flush=True)
            raise RuntimeError(f"gradio_app.py keluar prematur (code={proc.returncode}). Cek /content/hunyuan_wave2_server.log")
        try:
            with urllib.request.urlopen("http://127.0.0.1:7860/config", timeout=2) as r:
                if r.status == 200:
                    vram_now = subprocess.check_output(
                        ["nvidia-smi", "--query-gpu=memory.used,memory.total", "--format=csv,noheader"]
                    ).decode().strip()
                    print(f"[Server] SIAP dalam {time.time() - t0:.0f}s! Idle GPU VRAM: {vram_now}", flush=True)
                    return proc
        except Exception:
            time.sleep(5)
    raise TimeoutError("Server lokal Hunyuan3D-2.1 tidak merespons dalam 480 detik.")


def normalize_glb_for_unity(glb_path: pathlib.Path) -> bool:
    """Konversi embedded data: URI texture -> GLB binary bufferView agar Unity glTFast memuat mulus."""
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


def extract_path(item):
    if isinstance(item, str) and item:
        return item
    if isinstance(item, dict):
        return item.get("path") or item.get("value")
    return None


def update_zip_and_drive(use_drive: bool):
    glbs = sorted(FINAL_GLB_DIR.glob("*.glb"))
    with zipfile.ZipFile(ZIP_PATH, "w", zipfile.ZIP_DEFLATED) as zf:
        for glb in glbs:
            zf.write(glb, arcname=f"Wave2_Buildings/{glb.name}")
    if use_drive:
        DRIVE_BACKUP_DIR.mkdir(parents=True, exist_ok=True)
        shutil.copy2(ZIP_PATH, DRIVE_BACKUP_DIR / ZIP_PATH.name)


def run_wave2_batch(proc):
    print("\n=== [5/5] Batch Generating 16 Full-PBR Wave 2 GLBs ===", flush=True)
    FINAL_GLB_DIR.mkdir(parents=True, exist_ok=True)
    use_drive = pathlib.Path("/content/drive/MyDrive").exists()
    if use_drive:
        DRIVE_BACKUP_DIR.mkdir(parents=True, exist_ok=True)
        print(f"[Drive] Auto-backup aktif -> {DRIVE_BACKUP_DIR}", flush=True)

    from gradio_client import Client, handle_file
    client = Client("http://127.0.0.1:7860")

    done_count, fail_list = 0, []
    t0 = time.time()

    try:
        for idx, (asset_name, seed, _) in enumerate(WAVE2_ASSETS, 1):
            out_glb = FINAL_GLB_DIR / f"{asset_name}.glb"
            drive_glb = DRIVE_BACKUP_DIR / f"{asset_name}.glb"

            if not out_glb.exists() and use_drive and drive_glb.exists() and drive_glb.stat().st_size > 100_000:
                shutil.copy2(drive_glb, out_glb)
            if out_glb.exists() and out_glb.stat().st_size > 100_000:
                done_count += 1
                print(f"[{idx:02d}/16] SKIP (sudah selesai): {asset_name}.glb ({out_glb.stat().st_size / 1e6:.2f} MB)", flush=True)
                continue

            img_path = CONCEPT_DIR / f"{asset_name}.png"
            t_item = time.time()
            print(f"\n[{idx:02d}/16] Generating Wave2_Buildings/{asset_name}.glb (Hunyuan3D-2.1 Full PBR)...", flush=True)
            try:
                res = client.predict(
                    image=handle_file(str(img_path)),
                    mv_image_front=None,
                    mv_image_back=None,
                    mv_image_left=None,
                    mv_image_right=None,
                    steps=30,
                    guidance_scale=5.5,
                    seed=seed,
                    octree_resolution=320,
                    check_box_rembg=True,
                    num_chunks=8000,
                    randomize_seed=False,
                    api_name="/generation_all",
                )
                chosen = extract_path(res[1]) if isinstance(res, (list, tuple)) and len(res) > 1 else extract_path(res[0] if isinstance(res, (list, tuple)) else res)
                assert chosen and os.path.exists(chosen), f"Output tidak ditemukan: {res}"
                shutil.copy2(chosen, out_glb)
                normalize_glb_for_unity(out_glb)
                if use_drive:
                    shutil.copy2(out_glb, drive_glb)
                update_zip_and_drive(use_drive)
                done_count += 1
                print(f"  -> [OK] {out_glb.name} ({out_glb.stat().st_size / 1e6:.2f} MB, {time.time() - t_item:.1f}s)", flush=True)
            except Exception as ex:
                err_s = str(ex)
                print(f"  -> [ERROR] {asset_name}: {err_s}", flush=True)
                fail_list.append((asset_name, err_s))
                need_restart = (
                    not err_s.strip()
                    or proc.poll() is not None
                    or any(k in err_s.lower() for k in ("out of memory", "connection", "refused", "remote", "timed out", "broken pipe", "closed"))
                )
                if need_restart:
                    print("  -> Restarting local server untuk membersihkan VRAM/koneksi...", flush=True)
                    proc = start_hunyuan_local_server()
                    client = Client("http://127.0.0.1:7860")
    finally:
        update_zip_and_drive(use_drive)
        if proc.poll() is None:
            proc.terminate()

    zip_mb = ZIP_PATH.stat().st_size / (1024 * 1024) if ZIP_PATH.exists() else 0.0
    print("=" * 66, flush=True)
    print(f"AETHERVALE 2.0 WAVE 2 SELESAI! ({done_count}/16 GLB PBR) dalam {(time.time() - t0)/60:.1f} menit", flush=True)
    print(f"Download ZIP: {ZIP_PATH} ({zip_mb:.2f} MB)", flush=True)
    if use_drive:
        print(f"Google Drive Backup: {DRIVE_BACKUP_DIR}", flush=True)
    if fail_list:
        print("Gagal:", fail_list, flush=True)
    print("Jalankan Tools\\import_wave2_glbs_to_unity.ps1 di PC untuk ekstrak & import ke Unity!", flush=True)
    print("=" * 66, flush=True)

    try:
        from google.colab import files
        if ZIP_PATH.exists() and ZIP_PATH.stat().st_size > 1024:
            files.download(str(ZIP_PATH))
    except Exception as dl_ex:
        print(f"[Info] Auto-download dilewati ({dl_ex}); unduh manual dari sidebar Files Colab: {ZIP_PATH}", flush=True)


def mount_drive_safely():
    if pathlib.Path("/content/drive/MyDrive").exists():
        print("[Drive] Google Drive sudah ter-mount.", flush=True)
        return
    try:
        from google.colab import drive
        print("[Drive] Menghubungkan Google Drive agar hasil 100% aman dari putus koneksi...", flush=True)
        drive.mount("/content/drive")
    except Exception as ex:
        print(f"[Drive] Dilewati ({ex}) — lanjut pakai disk lokal /content.", flush=True)


def main():
    mount_drive_safely()
    check_gpu_and_env()
    ensure_hunyuan_ready()
    generate_missing_concepts_subprocess()
    apply_7_vram_patches()
    proc = start_hunyuan_local_server()
    run_wave2_batch(proc)


if __name__ == "__main__":
    main()

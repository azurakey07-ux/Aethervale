# -*- coding: utf-8 -*-
"""
Aethervale 2.0 — Mini Converter 4 Aset Konsep PNG -> Full-PBR GLB (Colab PRO L4 / A100)
Konversi 4 gambar konsep dari Assets/Art/Buildings/Concepts/ menjadi 4 model 3D Full-PBR (.glb):
  1. canal_watermill_bakery.glb
  2. apothecary_conservatory.glb
  3. aether_beast_sanctuary.glb
  4. scholars_relic_archive.glb

Cara pakai:
1. Upload Tools/4_extra_concepts.zip ke Colab (atau jalankan cell ini dan pilih 4_extra_concepts.zip saat diminta).
2. Tunggu ~6-8 menit di L4 (atau ~4 menit di A100) -> otomatis download AethervaleV2_4_Extra_GLBs.zip!
3. Ekstrak isi ZIP ke: My project/Assets/Art/Buildings/ lalu rebuild via menu Unity:
   Aethervale -> Build All V2 Scenes + Fase 0 Optimization
"""

import os
import sys
import time
import json
import struct
import base64
import shutil
import zipfile
import pathlib
import sysconfig
import urllib.request
import subprocess

REPO_DIR = pathlib.Path("/content/Hunyuan3D-2.1")
CONCEPT_DIR = pathlib.Path("/content/extra4_concepts")
OUT_DIR = pathlib.Path("/content/extra4_glbs")
ZIP_OUT = pathlib.Path("/content/AethervaleV2_4_Extra_GLBs.zip")

EXTRA4_ASSETS = [
    ("canal_watermill_bakery", "canal_watermill_bakery_ref.png", 401),
    ("apothecary_conservatory", "apothecary_conservatory_ref.png", 402),
    ("aether_beast_sanctuary", "aether_beast_sanctuary_ref.png", 403),
    ("scholars_relic_archive", "scholars_relic_archive_ref.png", 404),
]


def run_cmd(cmd, cwd=None):
    print(f"[CMD] {cmd}", flush=True)
    subprocess.check_call(cmd, shell=True, cwd=str(cwd) if cwd else None)


def ensure_concepts():
    CONCEPT_DIR.mkdir(parents=True, exist_ok=True)
    zip_cand = pathlib.Path("/content/4_extra_concepts.zip")
    if not all((CONCEPT_DIR / fn).exists() for _, fn, _ in EXTRA4_ASSETS):
        if not zip_cand.exists():
            try:
                from google.colab import files
                print("[Upload] Pilih file 4_extra_concepts.zip dari PC kamu...", flush=True)
                uploaded = files.upload()
                for k in uploaded:
                    if k.endswith(".zip"):
                        zip_cand = pathlib.Path("/content") / k
                    elif k.endswith(".png"):
                        shutil.move(str(pathlib.Path("/content") / k), str(CONCEPT_DIR / k))
            except Exception as ex:
                raise RuntimeError(f"Upload 4_extra_concepts.zip ke /content dulu! ({ex})")
        if zip_cand.exists():
            with zipfile.ZipFile(zip_cand, "r") as zf:
                zf.extractall(CONCEPT_DIR)
    for _, fn, _ in EXTRA4_ASSETS:
        assert (CONCEPT_DIR / fn).exists(), f"Konsep tidak ditemukan: {CONCEPT_DIR / fn}"
    print("[OK] Semua 4 gambar konsep siap di /content/extra4_concepts/!", flush=True)


def ensure_hunyuan():
    if not (REPO_DIR / "gradio_app.py").exists():
        run_cmd(f"git clone --depth 1 https://github.com/Tencent-Hunyuan/Hunyuan3D-2.1.git {REPO_DIR}")
    run_cmd("pip install -q --upgrade ninja pybind11 setuptools wheel audioop-lts fastapi pydantic starlette gradio gradio_client")
    run_cmd(
        "pip install -q \"transformers==4.46.3\" \"diffusers==0.31.0\" \"huggingface-hub>=0.25.0,<1.0\" "
        "accelerate safetensors trimesh pygltflib xatlas omegaconf pyyaml kornia uvicorn addict "
        "einops opencv-python imageio scikit-image rembg onnxruntime pymeshlab pytorch-lightning torchmetrics timm torchdiffeq"
    )
    site = pathlib.Path(sysconfig.get_paths()["purelib"])
    if not (site / "basicsr" / "__init__.py").exists():
        run_cmd("git clone --depth 1 -q https://github.com/XPixelGroup/BasicSR.git /tmp/BasicSR")
        shutil.copytree("/tmp/BasicSR/basicsr", site / "basicsr", dirs_exist_ok=True)
        (site / "basicsr" / "version.py").write_text("__version__ = '1.4.2'\n__gitsha__ = 'unknown'\nversion_info = (1, 4, 2)\n")
    deg = site / "basicsr" / "data" / "degradations.py"
    if deg.exists() and "functional_tensor" in deg.read_text(errors="ignore"):
        deg.write_text(deg.read_text(errors="ignore").replace(
            "from torchvision.transforms.functional_tensor import rgb_to_grayscale",
            "from torchvision.transforms.functional import rgb_to_grayscale",
        ))
    if not (site / "realesrgan" / "__init__.py").exists():
        run_cmd("git clone --depth 1 -q https://github.com/xinntao/Real-ESRGAN.git /tmp/Real-ESRGAN")
        shutil.copytree("/tmp/Real-ESRGAN/realesrgan", site / "realesrgan", dirs_exist_ok=True)
        (site / "realesrgan" / "version.py").write_text("__version__ = '0.3.0'\n__gitsha__ = 'unknown'\nversion_info = (0, 3, 0)\n")
    try:
        import custom_rasterizer  # noqa: F401
    except Exception:
        run_cmd("python3 setup.py install", cwd=REPO_DIR / "hy3dpaint" / "custom_rasterizer")
    dr = REPO_DIR / "hy3dpaint" / "DifferentiableRenderer"
    ext = sysconfig.get_config_var("EXT_SUFFIX") or ".so"
    if not (dr / f"mesh_inpaint_processor{ext}").exists():
        inc = subprocess.check_output(["python3", "-m", "pybind11", "--includes"]).decode().strip()
        run_cmd(f"c++ -O3 -Wall -shared -std=c++11 -fPIC {inc} mesh_inpaint_processor.cpp -o mesh_inpaint_processor{ext}", cwd=dr)
    mu = dr / "mesh_utils.py"
    if mu.exists() and "HAS_BPY" not in mu.read_text():
        mu.write_text(mu.read_text().replace("import bpy", "try:\n    import bpy\n    HAS_BPY = True\nexcept ImportError:\n    bpy = None\n    HAS_BPY = False"))
    esrgan = REPO_DIR / "hy3dpaint" / "ckpt" / "RealESRGAN_x4plus.pth"
    esrgan.parent.mkdir(parents=True, exist_ok=True)
    if not esrgan.exists():
        run_cmd(f"wget -q -O {esrgan} https://github.com/xinntao/Real-ESRGAN/releases/download/v0.1.0/RealESRGAN_x4plus.pth")


def patch_and_start_server():
    os.environ["PYTORCH_CUDA_ALLOC_CONF"] = "expandable_segments:True"
    subprocess.run(["git", "-C", str(REPO_DIR), "checkout", "--", "gradio_app.py", "hy3dpaint/utils/image_super_utils.py"], check=False)
    ga = REPO_DIR / "gradio_app.py"
    code = ga.read_text()
    helper = (
        "def _vram_mode(stage):\n    import gc\n"
        "    if stage != 'shape' and 'i23d_worker' in globals() and i23d_worker is not None: i23d_worker.to('cpu')\n"
        "    if stage != 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:\n"
        "        mv = tex_pipeline.models.get('multiview_model')\n"
        "        if mv is not None:\n            mv.pipeline.to('cpu')\n            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cpu')\n"
        "    gc.collect(); torch.cuda.empty_cache()\n"
        "    if stage == 'shape' and 'i23d_worker' in globals() and i23d_worker is not None: i23d_worker.to('cuda')\n"
        "    elif stage == 'tex' and 'tex_pipeline' in globals() and tex_pipeline is not None:\n"
        "        mv = tex_pipeline.models.get('multiview_model')\n"
        "        if mv is not None:\n            mv.pipeline.to('cuda')\n            if hasattr(mv, 'dino_v2'): mv.dino_v2.to('cuda')\n\n"
    )
    for o, n in [
        ("@spaces.GPU(duration=60)\ndef _gen_shape(", helper + "@spaces.GPU(duration=60)\ndef _gen_shape("),
        ("    outputs = i23d_worker(", '    _vram_mode("shape")\n    outputs = i23d_worker('),
        ("    time_meta['shape generation'] = time.time() - start_time", "    _vram_mode('none')\n    time_meta['shape generation'] = time.time() - start_time"),
        ("    path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)", '    _vram_mode("tex")\n    try:\n        path_textured = tex_pipeline(mesh_path=path, image_path=image, output_mesh_path=text_path, save_glb=False)\n    finally:\n        _vram_mode("none")'),
        ("conf = Hunyuan3DPaintConfig(max_num_view=8, resolution=768)", "conf = Hunyuan3DPaintConfig(max_num_view=6, resolution=512); conf.texture_size = 2048"),
        ("tex_pipeline = Hunyuan3DPaintPipeline(conf)", 'tex_pipeline = Hunyuan3DPaintPipeline(conf)\n            _vram_mode("none")'),
        ("    if args.low_vram_mode:\n        torch.cuda.empty_cache()", '    if args.low_vram_mode:\n        _vram_mode("none")'),
    ]:
        code = code.replace(o, n, 1)
    ga.write_text(code)
    isu = REPO_DIR / "hy3dpaint" / "utils" / "image_super_utils.py"
    if isu.exists() and "tile=0," in isu.read_text():
        isu.write_text(isu.read_text().replace("tile=0,", "tile=256,"))
    subprocess.run(["pkill", "-f", "gradio_app.py"], check=False)
    time.sleep(2)
    env = os.environ.copy()
    env["PYTHONPATH"] = f"{REPO_DIR}:{REPO_DIR / 'hy3dshape'}:{REPO_DIR / 'hy3dpaint'}:" + env.get("PYTHONPATH", "")
    log_f = open("/content/hy3d_extra4.log", "w")
    proc = subprocess.Popen(
        [sys.executable, "gradio_app.py", "--model_path", "tencent/Hunyuan3D-2.1", "--subfolder", "hunyuan3d-dit-v2-1", "--texgen_model_path", "tencent/Hunyuan3D-2.1", "--port", "7860", "--low_vram_mode"],
        cwd=str(REPO_DIR), env=env, stdout=log_f, stderr=subprocess.STDOUT,
    )
    for _ in range(96):
        try:
            if urllib.request.urlopen("http://127.0.0.1:7860/config", timeout=2).status == 200:
                print("[Server] Hunyuan3D-2.1 SIAP!", flush=True)
                return proc
        except Exception:
            time.sleep(5)
    raise TimeoutError("Server timeout")


def normalize_glb(glb_path: pathlib.Path):
    data = glb_path.read_bytes()
    if len(data) < 20 or data[:4] != b"glTF":
        return
    jlen, jtype = struct.unpack_from("<II", data, 12)
    if jtype != 0x4E4F534A:
        return
    gltf = json.loads(data[20:20 + jlen].decode("utf-8"))
    bin_off = 20 + jlen
    blen = struct.unpack_from("<II", data, bin_off)[0] if bin_off + 8 <= len(data) else 0
    bin_buf = bytearray(data[bin_off + 8:bin_off + 8 + blen]) if blen else bytearray()
    changed = False
    for img in gltf.get("images", []):
        uri = img.get("uri", "")
        if uri.startswith("data:") and ";base64," in uri:
            raw = base64.b64decode(uri.split(";base64,", 1)[1])
            mime = "image/jpeg" if raw[:3] == b"\xff\xd8\xff" else "image/png"
            while len(bin_buf) % 4 != 0:
                bin_buf.append(0)
            off = len(bin_buf)
            bin_buf.extend(raw)
            bv = len(gltf.setdefault("bufferViews", []))
            gltf["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(raw)})
            del img["uri"]
            img["bufferView"] = bv
            img["mimeType"] = mime
            changed = True
    if not changed:
        return
    while len(bin_buf) % 4 != 0:
        bin_buf.append(0)
    gltf["buffers"] = [{"byteLength": len(bin_buf)}]
    jb = bytearray(json.dumps(gltf, separators=(",", ":")).encode("utf-8"))
    while len(jb) % 4 != 0:
        jb.append(0x20)
    out = bytearray()
    out.extend(struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(jb) + 8 + len(bin_buf)))
    out.extend(struct.pack("<II", len(jb), 0x4E4F534A))
    out.extend(jb)
    out.extend(struct.pack("<II", len(bin_buf), 0x004E4942))
    out.extend(bin_buf)
    glb_path.write_bytes(bytes(out))


def main():
    ensure_concepts()
    ensure_hunyuan()
    proc = patch_and_start_server()
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    from gradio_client import Client, handle_file
    client = Client("http://127.0.0.1:7860")
    try:
        for idx, (name, png_name, seed) in enumerate(EXTRA4_ASSETS, 1):
            print(f"[{idx}/4] Converting {png_name} -> {name}.glb (Full PBR 2K)...", flush=True)
            res = client.predict(
                image=handle_file(str(CONCEPT_DIR / png_name)),
                mv_image_front=None, mv_image_back=None, mv_image_left=None, mv_image_right=None,
                steps=30, guidance_scale=5.5, seed=seed, octree_resolution=320,
                check_box_rembg=True, num_chunks=8000, randomize_seed=False,
                api_name="/generation_all",
            )
            item = res[1] if isinstance(res, (list, tuple)) and len(res) > 1 else res[0]
            chosen = item.get("path") or item.get("value") if isinstance(item, dict) else item
            dst = OUT_DIR / f"{name}.glb"
            shutil.copy2(chosen, dst)
            normalize_glb(dst)
            print(f"  -> [OK] {dst.name} ({dst.stat().st_size / 1e6:.2f} MB)", flush=True)
    finally:
        if proc.poll() is None:
            proc.terminate()
    with zipfile.ZipFile(ZIP_OUT, "w", zipfile.ZIP_DEFLATED) as zf:
        for glb in sorted(OUT_DIR.glob("*.glb")):
            zf.write(glb, arcname=glb.name)
    print(f"SELESAI 4/4! ZIP: {ZIP_OUT}", flush=True)
    try:
        from google.colab import files
        files.download(str(ZIP_OUT))
    except Exception:
        pass


if __name__ == "__main__":
    main()

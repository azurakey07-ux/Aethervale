"""
Hunyuan3D Hugging Face Space Client for Unity 6.6 URP (Aethervale)
Supports:
  - tencent/Hunyuan3D-2   (Text-to-3D & Image-to-3D with texture)
  - tencent/Hunyuan3D-2.1 (Image-to-3D with full PBR Albedo/Roughness/Metallic)

Usage:
  python hunyuan3d_generate.py --prompt "medieval dark stone watchtower..." --out ../Assets/Art/Buildings/bg3_watchtower.glb
  python hunyuan3d_generate.py --space tencent/Hunyuan3D-2.1 --image ref.png --out ../Assets/Art/Buildings/bg3_watchtower.glb
"""

import argparse
import base64
import json
import os
import shutil
import struct
import sys
from pathlib import Path
from gradio_client import Client, handle_file


def normalize_glb_for_unity(glb_path: Path) -> bool:
    """Convert base64 data-URI images into binary GLB bufferViews with exact MIME types for Unity glTFast."""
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
            if raw[:3] == b"\xff\xd8\xff":
                mime = "image/jpeg"
            elif raw[:8] == b"\x89PNG\r\n\x1a\n":
                mime = "image/png"
            else:
                mime = "image/png"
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


def inspect_glb(glb_path: Path) -> dict:
    """Parse GLB JSON chunk to report mesh/material/texture summary without external deps."""
    data = glb_path.read_bytes()
    if len(data) < 20 or data[:4] != b"glTF":
        return {"error": "Not a valid binary glTF (.glb) file", "size_bytes": len(data)}

    chunk_len, chunk_type = struct.unpack_from("<II", data, 12)
    if chunk_type != 0x4E4F534A:  # 'JSON'
        return {"error": "First GLB chunk is not JSON", "size_bytes": len(data)}

    gltf = json.loads(data[20 : 20 + chunk_len].decode("utf-8"))
    accessors = gltf.get("accessors", [])
    total_verts = 0
    total_tris = 0
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            pos_idx = prim.get("attributes", {}).get("POSITION")
            if pos_idx is not None and pos_idx < len(accessors):
                total_verts += accessors[pos_idx].get("count", 0)
            idx_acc = prim.get("indices")
            if idx_acc is not None and idx_acc < len(accessors):
                total_tris += accessors[idx_acc].get("count", 0) // 3

    mat_summary = []
    for mat in gltf.get("materials", []):
        pbr = mat.get("pbrMetallicRoughness", {})
        mat_summary.append(
            {
                "name": mat.get("name", "unnamed"),
                "hasBaseColorTex": "baseColorTexture" in pbr,
                "hasMetallicRoughnessTex": "metallicRoughnessTexture" in pbr,
                "hasNormalTex": "normalTexture" in mat,
                "hasOcclusionTex": "occlusionTexture" in mat,
            }
        )

    return {
        "file": str(glb_path),
        "size_mb": round(len(data) / (1024 * 1024), 2),
        "meshes": len(gltf.get("meshes", [])),
        "vertices": total_verts,
        "triangles": total_tris,
        "images": len(gltf.get("images", [])),
        "textures": len(gltf.get("textures", [])),
        "materials": mat_summary,
    }


def extract_filepath(item):
    if isinstance(item, str) and item:
        return item
    if isinstance(item, dict):
        return item.get("path") or item.get("value")
    return None


def generate_reference_image(prompt: str, ref_out: Path, hf_token: str | None, seed: int) -> Path:
    """Generate a clean white-background 3D concept render via Hugging Face FLUX.1-schnell."""
    studio_prompt = (
        f"{prompt}, single isolated 3D game asset centered in full frame with generous margin, "
        "elevated three-quarter isometric view, solid pure white studio background, no ground plane, "
        "no floor shadow, even soft neutral studio lighting, photorealistic PBR surface detail, AAA dark fantasy RPG"
    )
    print(f"[FLUX.1-schnell] Generating concept reference image...", flush=True)
    flux = Client("black-forest-labs/FLUX.1-schnell", token=hf_token)
    res = flux.predict(
        prompt=studio_prompt,
        seed=seed,
        randomize_seed=(seed == 1234),
        width=1024,
        height=1024,
        num_inference_steps=4,
        api_name="/infer",
    )
    img_path = extract_filepath(res[0]) if isinstance(res, (list, tuple)) else extract_filepath(res)
    if not img_path or not os.path.exists(img_path):
        raise RuntimeError(f"FLUX.1-schnell did not return a valid image file: {res}")
    ref_out.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(img_path, ref_out)
    print(f"[FLUX.1-schnell] Reference saved: {ref_out}", flush=True)
    return ref_out


def run_trellis2(image_path: str, out_path: Path, hf_token: str | None, seed: int, resolution: str, decimation: int, tex_size: int):
    """Run microsoft/TRELLIS.2 (Image-to-3D with full PBR Albedo/Roughness/Metallic)."""
    print(f"[TRELLIS.2] Connecting to microsoft/TRELLIS.2 (token={'yes' if hf_token else 'anonymous'})...", flush=True)
    client = Client("microsoft/TRELLIS.2", token=hf_token)

    print("[TRELLIS.2] Starting session & preprocessing image...", flush=True)
    client.predict(api_name="/start_session")
    prep = client.predict(input=handle_file(image_path), api_name="/preprocess_image")
    prep_path = extract_filepath(prep) or image_path

    print(f"[TRELLIS.2] Generating 3D PBR asset (resolution={resolution}, seed={seed})...", flush=True)
    client.predict(
        image=handle_file(prep_path),
        seed=seed,
        resolution=resolution,
        ss_guidance_strength=7.5,
        ss_guidance_rescale=0.7,
        ss_sampling_steps=12,
        ss_rescale_t=5.0,
        shape_slat_guidance_strength=7.5,
        shape_slat_guidance_rescale=0.5,
        shape_slat_sampling_steps=12,
        shape_slat_rescale_t=3.0,
        tex_slat_guidance_strength=1.0,
        tex_slat_guidance_rescale=0.0,
        tex_slat_sampling_steps=12,
        tex_slat_rescale_t=3.0,
        api_name="/image_to_3d",
    )

    print(f"[TRELLIS.2] Extracting GLB (decimation={decimation}, texture_size={tex_size})...", flush=True)
    ext = client.predict(
        decimation_target=decimation,
        texture_size=tex_size,
        api_name="/extract_glb",
    )
    glb_src = extract_filepath(ext[1]) if (isinstance(ext, (list, tuple)) and len(ext) > 1) else extract_filepath(ext[0] if isinstance(ext, (list, tuple)) else ext)
    if not glb_src or not os.path.exists(glb_src):
        raise RuntimeError(f"TRELLIS.2 did not return a valid GLB file: {ext}")

    out_path.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(glb_src, out_path)
    print(f"[TRELLIS.2] Saved to: {out_path}", flush=True)
    summary = inspect_glb(out_path)
    print("[TRELLIS.2] GLB Inspection:", json.dumps(summary, indent=2), flush=True)


def main():
    parser = argparse.ArgumentParser(description="Generate 3D PBR GLB via Hugging Face (Hunyuan3D / TRELLIS.2)")
    parser.add_argument("--space", default="microsoft/TRELLIS.2", help="HF Space ID (microsoft/TRELLIS.2, tencent/Hunyuan3D-2.1, or tencent/Hunyuan3D-2)")
    parser.add_argument("--prompt", default="", help="Text prompt (auto-generates concept image via FLUX.1-schnell if --image omitted)")
    parser.add_argument("--image", default="", help="Input image path (skips FLUX.1-schnell)")
    parser.add_argument("--out", required=True, help="Output .glb file path")
    parser.add_argument("--steps", type=int, default=30, help="Hunyuan3D inference steps (default: 30)")
    parser.add_argument("--guidance", type=float, default=5.0, help="Hunyuan3D guidance scale (default: 5.0)")
    parser.add_argument("--octree", type=int, default=256, help="Hunyuan3D octree resolution (16-512, default: 256)")
    parser.add_argument("--resolution", default="1024", choices=["512", "1024", "1536"], help="TRELLIS.2 resolution (default: 1024)")
    parser.add_argument("--decimation", type=int, default=100000, help="TRELLIS.2 decimation target (100000-500000, default: 100000)")
    parser.add_argument("--tex-size", type=int, default=2048, help="TRELLIS.2 PBR texture size (1024-4096, default: 2048)")
    parser.add_argument("--seed", type=int, default=1234, help="Random seed")
    parser.add_argument("--shape-only", action="store_true", help="Hunyuan3D: call /shape_generation instead of /generation_all")
    parser.add_argument("--reduce-faces", type=int, default=0, help="Hunyuan3D: optional target face count via /on_export_click")
    args = parser.parse_args()

    hf_token = os.environ.get("HF_TOKEN") or None
    out_path = Path(args.out).resolve()
    image_path = args.image

    if not image_path:
        if not args.prompt:
            print("[ERROR] Provide either --image <path> or --prompt <text>.", file=sys.stderr)
            sys.exit(2)
        ref_out = out_path.with_name(out_path.stem + "_ref.png")
        image_path = str(generate_reference_image(args.prompt, ref_out, hf_token, args.seed))

    if "trellis" in args.space.lower():
        run_trellis2(image_path, out_path, hf_token, args.seed, args.resolution, args.decimation, args.tex_size)
        return

    print(f"[Hunyuan3D] Connecting to {args.space} (token={'yes' if hf_token else 'anonymous'})...", flush=True)
    client = Client(args.space, token=hf_token)

    api_name = "/shape_generation" if args.shape_only else "/generation_all"
    img_arg = handle_file(image_path)

    kwargs = dict(
        image=img_arg,
        mv_image_front=None,
        mv_image_back=None,
        mv_image_left=None,
        mv_image_right=None,
        steps=args.steps,
        guidance_scale=args.guidance,
        seed=args.seed,
        octree_resolution=args.octree,
        check_box_rembg=True,
        num_chunks=8000,
        randomize_seed=(args.seed == 1234),
        api_name=api_name,
    )

    if "2.1" not in args.space and not args.space.startswith(("http://", "https://")):
        kwargs["caption"] = ""

    print(f"[Hunyuan3D] Running {api_name} (steps={args.steps}, octree={args.octree})...", flush=True)
    result = client.predict(**kwargs)

    # /generation_all returns: (white_mesh_file, textured_mesh_file, html, stats, seed)
    # /shape_generation returns: (white_mesh_file, html, stats, seed)
    file_out = extract_filepath(result[0]) if len(result) > 0 else None
    file_out2 = extract_filepath(result[1]) if (not args.shape_only and len(result) > 1) else None
    stats = result[3] if (not args.shape_only and len(result) > 3) else (result[2] if len(result) > 2 else {})

    print(f"[Hunyuan3D] Generation complete! Mesh stats: {json.dumps(stats)}", flush=True)
    chosen_src = file_out2 or file_out

    if args.reduce_faces > 0 and file_out:
        print(f"[Hunyuan3D] Exporting simplified GLB (target_face_num={args.reduce_faces})...", flush=True)
        export_res = client.predict(
            file_out=handle_file(file_out),
            file_out2=handle_file(file_out2) if file_out2 else None,
            file_type="glb",
            reduce_face=True,
            export_texture=(not args.shape_only),
            target_face_num=args.reduce_faces,
            api_name="/on_export_click",
        )
        exported = extract_filepath(export_res[1]) if len(export_res) > 1 else None
        if exported and os.path.exists(exported):
            chosen_src = exported

    if not chosen_src or not os.path.exists(chosen_src):
        print(f"[ERROR] No output file found in result: {result}", file=sys.stderr)
        sys.exit(3)

    out_path = Path(args.out).resolve()
    out_path.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(chosen_src, out_path)
    if normalize_glb_for_unity(out_path):
        print("[Hunyuan3D] Normalized GLB binary bufferViews & MIME types for Unity glTFast.", flush=True)
    print(f"[Hunyuan3D] Saved to: {out_path}", flush=True)

    summary = inspect_glb(out_path)
    print("[Hunyuan3D] GLB Inspection:", json.dumps(summary, indent=2), flush=True)


if __name__ == "__main__":
    main()

"""
Poly Haven CC0 Asset Downloader & Unity URP PBR Texture Packer
Builds the GTX-1650-friendly photorealistic asset pack for BG3_WildernessVerticalSlice.

All assets downloaded from https://polyhaven.com (License: CC0 1.0 Public Domain).
"""

import json
import os
import sys
from pathlib import Path
import requests
from PIL import Image

BASE_DIR = Path(__file__).resolve().parent.parent / "Assets" / "BG3_VerticalSlice"
TEX_DIR = BASE_DIR / "Textures"
HDRI_DIR = BASE_DIR / "HDRI"
MOD_DIR = BASE_DIR / "Models"

SESSION = requests.Session()
SESSION.headers.update({"User-Agent": "Aethervale-BG3-VerticalSlice-AssetFetcher/1.0"})


def fetch_json(url: str) -> dict:
    r = SESSION.get(url, timeout=30)
    r.raise_for_status()
    return r.json()


def download_file(url: str, dst: Path) -> Path:
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists() and dst.stat().st_size > 100:
        return dst
    with SESSION.get(url, stream=True, timeout=60) as r:
        r.raise_for_status()
        tmp = dst.with_suffix(dst.suffix + ".part")
        with open(tmp, "wb") as f:
            for chunk in r.iter_content(chunk_size=131072):
                if chunk:
                    f.write(chunk)
        tmp.replace(dst)
    return dst


def pick_url(map_dict: dict, preferred_res: str = "2k") -> str | None:
    if not isinstance(map_dict, dict):
        return None
    for res in (preferred_res, "2k", "1k"):
        if res in map_dict and isinstance(map_dict[res], dict):
            for fmt in ("png", "jpg", "hdr", "exr"):
                if fmt in map_dict[res] and "url" in map_dict[res][fmt]:
                    return map_dict[res][fmt]["url"]
    return None


def download_hdri(asset_id: str, res: str = "2k"):
    print(f"[HDRI] Fetching {asset_id} ({res})...", flush=True)
    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
    url = files["hdri"][res]["hdr"]["url"]
    dst = HDRI_DIR / f"{asset_id}_{res}.hdr"
    download_file(url, dst)
    print(f"  -> {dst.name} ({dst.stat().st_size // 1024} KB)", flush=True)


def pack_terrain_layer(asset_id: str, out_prefix: str, res: str = "2k"):
    """
    Produces 3 GTX-1650-friendly textures per terrain layer:
      - {prefix}_AlbedoHeight.png  (RGB = Albedo, A = Displacement/Height)
      - {prefix}_Normal.png        (OpenGL Normal Map +Y Up)
      - {prefix}_ARM.png           (R = AO, G = Roughness, B = Metallic)
    """
    out_dir = TEX_DIR / "Terrain"
    albedo_h_path = out_dir / f"{out_prefix}_AlbedoHeight.png"
    norm_path = out_dir / f"{out_prefix}_Normal.png"
    arm_path = out_dir / f"{out_prefix}_ARM.png"
    if albedo_h_path.exists() and norm_path.exists() and arm_path.exists():
        print(f"[Terrain] Cached: {out_prefix}", flush=True)
        return

    print(f"[Terrain] Downloading & packing {asset_id} -> {out_prefix} ({res})...", flush=True)
    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
    tmp_dir = BASE_DIR / "_tmp_raw" / asset_id

    diff_url = pick_url(files.get("Diffuse"), res)
    disp_url = pick_url(files.get("Displacement"), res)
    nor_url = pick_url(files.get("nor_gl"), res)
    arm_url = pick_url(files.get("arm"), res)

    diff_raw = download_file(diff_url, tmp_dir / "diff.jpg")
    nor_raw = download_file(nor_url, tmp_dir / "nor_gl.png")
    arm_raw = download_file(arm_url, tmp_dir / "arm.png")

    out_dir.mkdir(parents=True, exist_ok=True)
    diff_img = Image.open(diff_raw).convert("RGB")
    if disp_url:
        disp_raw = download_file(disp_url, tmp_dir / "disp.png")
        disp_img = Image.open(disp_raw).convert("L").resize(diff_img.size, Image.Resampling.BILINEAR)
    else:
        disp_img = Image.new("L", diff_img.size, 128)

    r, g, b = diff_img.split()
    Image.merge("RGBA", (r, g, b, disp_img)).save(albedo_h_path, optimize=True)
    Image.open(nor_raw).convert("RGB").save(norm_path, optimize=True)
    Image.open(arm_raw).convert("RGB").save(arm_path, optimize=True)
    print(f"  -> Packed {out_prefix} ({diff_img.size[0]}x{diff_img.size[1]})", flush=True)


def pack_urp_lit_material(asset_id: str, out_prefix: str, res: str = "2k"):
    """
    Produces Unity URP/Lit-ready PBR maps:
      - {prefix}_Albedo.png
      - {prefix}_Normal.png               (OpenGL +Y Up)
      - {prefix}_MetallicSmoothness.png   (R = Metallic, G = AO, B = 0, A = Smoothness = 1 - Roughness)
    """
    out_dir = TEX_DIR / "PropsAndArch"
    alb_path = out_dir / f"{out_prefix}_Albedo.png"
    norm_path = out_dir / f"{out_prefix}_Normal.png"
    ms_path = out_dir / f"{out_prefix}_MetallicSmoothness.png"
    if alb_path.exists() and norm_path.exists() and ms_path.exists():
        print(f"[URP Lit] Cached: {out_prefix}", flush=True)
        return

    print(f"[URP Lit] Downloading & packing {asset_id} -> {out_prefix} ({res})...", flush=True)
    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
    tmp_dir = BASE_DIR / "_tmp_raw" / asset_id

    diff_raw = download_file(pick_url(files.get("Diffuse"), res), tmp_dir / "diff.jpg")
    nor_raw = download_file(pick_url(files.get("nor_gl"), res), tmp_dir / "nor_gl.png")
    arm_raw = download_file(pick_url(files.get("arm"), res), tmp_dir / "arm.png")

    out_dir.mkdir(parents=True, exist_ok=True)
    diff_img = Image.open(diff_raw).convert("RGB")
    diff_img.save(alb_path, optimize=True)
    Image.open(nor_raw).convert("RGB").save(norm_path, optimize=True)

    arm_img = Image.open(arm_raw).convert("RGB")
    ao_ch, rough_ch, met_ch = arm_img.split()
    smooth_ch = Image.eval(rough_ch, lambda v: max(0, min(255, 255 - v)))
    zero_ch = Image.new("L", arm_img.size, 0)
    # URP Lit reads Metallic from R, Smoothness from A; Occlusion Map reads from G!
    Image.merge("RGBA", (met_ch, ao_ch, zero_ch, smooth_ch)).save(ms_path, optimize=True)
    print(f"  -> Packed {out_prefix} ({diff_img.size[0]}x{diff_img.size[1]})", flush=True)


def pack_fir_tree_textures(res: str = "1k"):
    """Download real scanned pine bark + pine twig alpha card PBR maps from fir_tree_01."""
    out_dir = TEX_DIR / "Foliage"
    twig_alb = out_dir / "FirTwig_AlbedoAlpha.png"
    twig_nor = out_dir / "FirTwig_Normal.png"
    bark_alb = out_dir / "FirBark_Albedo.png"
    bark_nor = out_dir / "FirBark_Normal.png"
    bark_ms = out_dir / "FirBark_MetallicSmoothness.png"
    if all(p.exists() for p in (twig_alb, twig_nor, bark_alb, bark_nor, bark_ms)):
        print("[Foliage] Cached: fir_tree_01 textures", flush=True)
        return

    print(f"[Foliage] Downloading scanned pine bark & twig maps from fir_tree_01 ({res})...", flush=True)
    files = fetch_json("https://api.polyhaven.com/files/fir_tree_01")
    tmp_dir = BASE_DIR / "_tmp_raw" / "fir_tree_01"
    out_dir.mkdir(parents=True, exist_ok=True)

    t_diff = Image.open(download_file(pick_url(files["twig_diff"], res), tmp_dir / "twig_diff.png")).convert("RGB")
    t_alpha = Image.open(download_file(pick_url(files["twig_alpha"], res), tmp_dir / "twig_alpha.png")).convert("L").resize(t_diff.size)
    r, g, b = t_diff.split()
    Image.merge("RGBA", (r, g, b, t_alpha)).save(twig_alb, optimize=True)
    Image.open(download_file(pick_url(files["twig_nor_gl"], res), tmp_dir / "twig_nor.png")).convert("RGB").save(twig_nor, optimize=True)

    b_diff = Image.open(download_file(pick_url(files["bark_diff"], res), tmp_dir / "bark_diff.png")).convert("RGB")
    b_diff.save(bark_alb, optimize=True)
    Image.open(download_file(pick_url(files["bark_nor_gl"], res), tmp_dir / "bark_nor.png")).convert("RGB").save(bark_nor, optimize=True)
    b_arm = Image.open(download_file(pick_url(files["bark_arm"], res), tmp_dir / "bark_arm.png")).convert("RGB")
    ao_ch, rough_ch, met_ch = b_arm.split()
    smooth_ch = Image.eval(rough_ch, lambda v: max(0, min(255, 255 - v)))
    Image.merge("RGBA", (met_ch, ao_ch, Image.new("L", b_arm.size, 0), smooth_ch)).save(bark_ms, optimize=True)
    print("  -> Packed FirBark & FirTwig PBR cards", flush=True)


def download_gltf_model(asset_id: str, res: str = "1k"):
    """Download complete Poly Haven GLTF 1K package (.gltf + .bin + textures) for Unity glTFast."""
    model_dir = MOD_DIR / asset_id
    gltf_dst = model_dir / f"{asset_id}_{res}.gltf"
    if gltf_dst.exists() and gltf_dst.stat().st_size > 100:
        print(f"[Model] Cached: {asset_id}", flush=True)
        return

    print(f"[Model] Downloading {asset_id} (gltf {res})...", flush=True)
    files = fetch_json(f"https://api.polyhaven.com/files/{asset_id}")
    g_entry = files["gltf"][res]["gltf"]
    download_file(g_entry["url"], gltf_dst)
    for rel_path, meta in (g_entry.get("include") or {}).items():
        inc_dst = model_dir / rel_path
        download_file(meta["url"], inc_dst)
    print(f"  -> Saved {asset_id} ({len(g_entry.get('include') or {}) + 1} files)", flush=True)


def cleanup_tmp():
    tmp_dir = BASE_DIR / "_tmp_raw"
    if tmp_dir.exists():
        import shutil
        shutil.rmtree(tmp_dir, ignore_errors=True)


def main():
    # 1. Atmospheric Golden-Hour HDRI Sky
    download_hdri("autumn_field_puresky", "2k")

    # 2. 4-Layer Real Photogrammetry Terrain PBR (2K)
    pack_terrain_layer("forest_floor", "T0_ForestFloor", "2k")
    pack_terrain_layer("brown_mud_leaves_01", "T1_MudLeavesRoad", "2k")
    pack_terrain_layer("cliff_side", "T2_CliffRock", "2k")
    pack_terrain_layer("cobblestone_floor_02", "T3_MedievalCobble", "2k")

    # 3. Real Photogrammetry Medieval Architecture & Riverbed PBR (2K / 1K)
    pack_urp_lit_material("castle_wall_varriation", "Arch_CastleStone", "2k")
    pack_urp_lit_material("dark_wooden_planks", "Arch_DarkOak", "2k")
    pack_urp_lit_material("clay_roof_tiles_02", "Arch_SlateClayRoof", "2k")
    pack_urp_lit_material("ganges_river_pebbles", "River_Pebbles", "1k")

    # 4. Real Scanned Forest Pine Bark + Pine Twig Foliage Cards (1K)
    pack_fir_tree_textures("1k")

    # 5. 9 Lightweight Real Photogrammetry 3D Models (1K GLTF, GTX 1650 budget)
    for model_id in (
        "boulder_01",
        "dead_tree_trunk",
        "dead_tree_trunk_02",
        "fern_02",
        "grass_medium_01",
        "grass_medium_02",
        "barrel_03",
        "Lantern_01",
        "WoodenTable_01",
    ):
        download_gltf_model(model_id, "1k")

    cleanup_tmp()
    print("\n[DONE] All Poly Haven CC0 BG3 Vertical Slice assets downloaded & packed!", flush=True)


if __name__ == "__main__":
    main()

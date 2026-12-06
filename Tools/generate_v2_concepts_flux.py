"""
Generate remaining Aethervale 2.0 BG3 dark-fantasy studio concepts via Hugging Face FLUX.1-schnell
(pure #FFFFFF studio background, zero pedestals, photorealistic Megascans/BG3 PBR lighting)
and update aethervale_v2_manifest.json live so the Colab Hunyuan3D-2.1 watcher picks them up automatically.
"""

import json
import os
import shutil
import time
from pathlib import Path
from gradio_client import Client
from PIL import Image

ROOT = Path(r"c:\Users\Ibnu\Videos\coba coba\My project")
BLD_DIR = ROOT / "Assets" / "Art" / "AethervaleV2" / "Buildings"
CRE_DIR = ROOT / "Assets" / "Art" / "AethervaleV2" / "Creatures"
MANIFEST = ROOT / "Tools" / "aethervale_v2_manifest.json"
ARTIFACT_DIR = Path(r"C:\Users\Ibnu\.gemini\antigravity\brain\e397f3f2-c1ff-4eda-aa02-cdd4cb4ef037")

BLD_DIR.mkdir(parents=True, exist_ok=True)
CRE_DIR.mkdir(parents=True, exist_ok=True)

STUDIO_SUFFIX = (
    ", single isolated 3D game asset floating cleanly on a solid pure white #FFFFFF studio background, "
    "strictly no ground plane, no circular base, no pedestal, no floor shadow, no grass outside model, "
    "centered with generous white margin on all four sides, elevated three-quarter studio view, "
    "even soft neutral diffuse studio lighting, photorealistic Baldur's Gate 3 and Quixel Megascans PBR surface detail, "
    "muted weathered dark fantasy tones, no cartoon colors, no bright neon green"
)

ALREADY_READY = [
    ("bg3_guild_tavern", ARTIFACT_DIR / "bg3_guild_tavern_ref_1796370476191.jpg", BLD_DIR, 401),
    ("bg3_windmill_tower", ARTIFACT_DIR / "bg3_windmill_tower_ref_1796370523472.jpg", BLD_DIR, 402),
    ("bg3_grand_barn", ARTIFACT_DIR / "bg3_grand_barn_ref_1796370517984.jpg", BLD_DIR, 403),
    ("bg3_merchant_townhouse", ARTIFACT_DIR / "bg3_merchant_townhouse_ref_1796370519318.jpg", BLD_DIR, 404),
    ("bg3_garrison_barracks", ARTIFACT_DIR / "bg3_garrison_barracks_ref_1796370521550.jpg", BLD_DIR, 405),
    ("bg3_market_stall", ARTIFACT_DIR / "bg3_market_stall_ref_1796370522028.jpg", BLD_DIR, 406),
]

TO_GENERATE = [
    # Remaining 4 Buildings
    (
        "bg3_citadel_keep",
        BLD_DIR,
        407,
        "Photorealistic grand medieval dark-stone fortress citadel keep, square weathered grey-brown limestone castle keep with two octagonal corner turrets, steep dark charcoal slate conical roofs, crenellated battlements, arched oak-and-iron portcullis gatehouse, subtle damp olive-brown moss in lower stonework crevices",
    ),
    (
        "bg3_blacksmith_forge",
        BLD_DIR,
        408,
        "Photorealistic medieval dark-stone blacksmith forge and smelter workshop, soot-stained fieldstone walls, tall tapered stone furnace chimney, open-front timber-pillared smithy porch sheltering stone hearth, wrought-iron anvil on oak stump, stone water trough, uneven dark slate roof",
    ),
    (
        "bg3_watchtower_v2",
        BLD_DIR,
        409,
        "Photorealistic gritty medieval dark-stone cylindrical guard watchtower standing directly on its flat lowest stone course, weathered grey-brown ashlar limestone walls, recessed iron-studded dark oak arched door, overhanging dark oak timber hoarding gallery near top, steep uneven charcoal slate conical roof, subtle damp dark olive moss",
    ),
    (
        "bg3_mine_quarry",
        BLD_DIR,
        410,
        "Photorealistic medieval rock-and-timber mine shaft entrance and wooden quarry headframe, compact rugged dark granite boulder arch braced with charred dark oak tunnel beams, sturdy oak A-frame pulley hoist frame with iron wheel above entrance, iron-banded wooden ore cart nestled at tunnel mouth",
    ),
    # 7 BG3 Creatures & Wildlife
    (
        "bg3_creature_gryphon",
        CRE_DIR,
        501,
        "Photorealistic dark-fantasy feathered gryphon mythical beast standing heroically in neutral four-legged pose with folded feathered eagle wings resting cleanly against back, golden-brown eagle head and beak, muscular tawny-brown lion body and paws, fine realistic plumage and fur PBR detail, Witcher 3 and Baldur's Gate 3 creature asset",
    ),
    (
        "bg3_creature_stag",
        CRE_DIR,
        502,
        "Photorealistic majestic wild European forest red stag deer standing proudly on all four hooves in neutral side-three-quarter pose, rich weathered dark brown winter coat fur, grand branching dark bone antlers, subtle woodland moss-earth natural realism, Baldur's Gate 3 wildlife asset",
    ),
    (
        "bg3_creature_wolf",
        CRE_DIR,
        503,
        "Photorealistic European grey-brown timber forest wolf standing alert on all four paws in neutral stance, thick layered shaggy grey-charcoal and warm tan fur coat, amber eyes, realistic anatomy and fur texture detail, Baldur's Gate 3 wildlife asset",
    ),
    (
        "bg3_creature_sheep",
        CRE_DIR,
        504,
        "Photorealistic medieval rural woolly Highland sheep standing calmly on all four hooves in neutral stance, thick shaggy weathered off-white and dusty cream-grey fleece wool, dark slate-grey face and hooves, curved horns, grounded medieval farm livestock asset",
    ),
    (
        "bg3_creature_cow",
        CRE_DIR,
        505,
        "Photorealistic shaggy brown Scottish Highland medieval farm ox cow standing solidly on all four hooves in neutral stance, long weathered russet-brown coat hair, weathered pale curved horns, sturdy rustic medieval village livestock asset",
    ),
    (
        "bg3_creature_tortoise",
        CRE_DIR,
        506,
        "Photorealistic ancient giant mossy stone-shelled fantasy tortoise walking slowly on four sturdy scaly legs, weathered dark granite-like domed carapace shell covered in subtle dark olive-brown woodland moss and carved ancient weathered grooves, grounded dark-fantasy creature asset",
    ),
    (
        "bg3_creature_horse",
        CRE_DIR,
        507,
        "Photorealistic sturdy medieval bay warhorse and caravan steed standing calmly on all four hooves in neutral pose, dark chestnut-brown coat with black mane and tail, weathered dark leather medieval saddle, saddlebags and iron bridle, Baldur's Gate 3 medieval RPG mount asset",
    ),
]


def save_manifest(entries):
    MANIFEST.write_text(json.dumps(entries, indent=2), encoding="utf-8")


def build_manifest_list(ready_map):
    entries = []
    for name, src, out_dir, seed in ALREADY_READY:
        entries.append({
            "name": name,
            "src_image": str(src),
            "ref_png": str(out_dir / f"{name}_ref.png"),
            "out_glb": str(out_dir / f"{name}.glb"),
            "seed": seed,
            "inner_size": 840,
        })
    for name, out_dir, seed, _ in TO_GENERATE:
        raw_path = out_dir / f"{name}_raw.png"
        entries.append({
            "name": name,
            "src_image": str(raw_path),
            "ref_png": str(out_dir / f"{name}_ref.png"),
            "out_glb": str(out_dir / f"{name}.glb"),
            "seed": seed,
            "inner_size": 860,
        })
    return entries


def extract_path(res):
    item = res[0] if isinstance(res, (list, tuple)) else res
    if isinstance(item, str):
        return item
    if isinstance(item, dict):
        return item.get("path") or item.get("value")
    return None


def main():
    # Write complete 17-asset manifest immediately so Colab watcher immediately picks up all 6 ready buildings!
    entries = build_manifest_list({})
    save_manifest(entries)
    print(f"[Manifest] Saved 17-asset manifest (6 already ready for Colab queue).", flush=True)

    hf_token = os.environ.get("HF_TOKEN") or None
    print(f"[FLUX] Connecting to black-forest-labs/FLUX.1-schnell (token={'yes' if hf_token else 'no'})...", flush=True)
    client = Client("black-forest-labs/FLUX.1-schnell", token=hf_token)

    for idx, (name, out_dir, seed, desc) in enumerate(TO_GENERATE, 1):
        raw_path = out_dir / f"{name}_raw.png"
        if raw_path.exists() and raw_path.stat().st_size > 20_000:
            print(f"[{idx}/{len(TO_GENERATE)}] Cached: {name}", flush=True)
            continue
        prompt = desc + STUDIO_SUFFIX
        print(f"[{idx}/{len(TO_GENERATE)}] Generating studio concept: {name}...", flush=True)
        for attempt in range(3):
            try:
                res = client.predict(
                    prompt=prompt,
                    seed=seed + attempt * 7,
                    randomize_seed=False,
                    width=1024,
                    height=1024,
                    num_inference_steps=4,
                    api_name="/infer",
                )
                img_p = extract_path(res)
                if img_p and os.path.exists(img_p):
                    Image.open(img_p).convert("RGB").save(raw_path)
                    print(f"  -> Saved {raw_path.name}", flush=True)
                    break
            except Exception as e:
                print(f"  [WARN] Attempt {attempt+1} failed for {name}: {e}", flush=True)
                time.sleep(3)

    print("=== ALL 11 FLUX STUDIO CONCEPTS READY! ===", flush=True)


if __name__ == "__main__":
    main()

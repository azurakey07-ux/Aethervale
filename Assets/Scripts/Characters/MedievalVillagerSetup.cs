// ============================================================
// MedievalVillagerSetup.cs
// Setup awal karakter "Medieval Villager" di Unity.
// Dependensi: TIDAK ADA plugin berbayar. Bekerja dengan hasil impor
// glTFast (gratis: com.unity.cloud.gltfast) ATAU fallback primitif
// dari menu Tools > Medieval Villager.
// Letakkan di: Assets/Scripts/Characters/
// ============================================================
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public class MedievalVillagerSetup : MonoBehaviour
{
    // Kontrak nama node — harus cocok dengan medieval_villager_manifest.json
    public static readonly string[] ExpectedParts =
    {
        "Hips", "Spine", "Chest", "Torso_Tunic", "Neck", "Head",
        "LeftArm", "LeftLowerArm", "LeftHand",
        "RightArm", "RightLowerArm", "RightHand",
        "Belt_Pouch",
        "LeftLeg", "LeftLowerLeg", "LeftFoot", "Boot_Left",
        "RightLeg", "RightLowerLeg", "RightFoot", "Boot_Right"
    };

    [Header("Setup Otomatis")]
    public bool runOnAwake = true;
    public bool addCharacterController = true;
    public bool addProceduralIdle = true;

    private void Awake()
    {
        if (runOnAwake)
        {
            SetupCharacter();
        }
    }

    [ContextMenu("Setup Character")]
    public void SetupCharacter()
    {
        // 1. Validasi seluruh 21 nama bagian
        Dictionary<string, Transform> map = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!map.ContainsKey(t.name))
                map[t.name] = t;
        }

        List<string> missing = new List<string>();
        foreach (string part in ExpectedParts)
        {
            if (!map.ContainsKey(part))
                missing.Add(part);
        }

        if (missing.Count > 0)
        {
            Debug.LogWarning($"[MedievalVillagerSetup] Bagian belum ditemukan ({missing.Count}): {string.Join(", ", missing)}", this);
        }

        // 2. Grounding idempoten ke pivot bawah kaki (Y = 0 lokal)
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds totalBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                totalBounds.Encapsulate(renderers[i].bounds);

            float minYOffset = totalBounds.min.y - transform.position.y;
            if (Mathf.Abs(minYOffset) > 0.002f)
            {
                foreach (Transform child in transform)
                {
                    Vector3 lp = child.localPosition;
                    lp.y -= minYOffset;
                    child.localPosition = lp;
                }
            }

            float height = Mathf.Clamp(totalBounds.size.y, 1.2f, 2.2f);
            if (addCharacterController)
            {
                CharacterController cc = GetComponent<CharacterController>();
                if (cc == null) cc = gameObject.AddComponent<CharacterController>();
                cc.height = height;
                cc.radius = Mathf.Clamp(height * 0.16f, 0.22f, 0.35f);
                cc.center = new Vector3(0f, height * 0.5f, 0f);
                cc.stepOffset = 0.25f;
            }
        }

        // 3. Pasang idle prosedural ringan berbasis pivot sendi
        if (addProceduralIdle && GetComponent<MedievalVillagerProceduralIdle>() == null)
        {
            gameObject.AddComponent<MedievalVillagerProceduralIdle>();
        }
    }
}

public class MedievalVillagerProceduralIdle : MonoBehaviour
{
    [Range(0.5f, 3.0f)] public float breathingSpeed = 1.6f;
    [Range(0f, 5f)] public float chestPitchAmplitude = 1.8f;
    [Range(0f, 6f)] public float armSwingAmplitude = 2.2f;
    [Range(0f, 5f)] public float headLookAmplitude = 2.5f;

    private Transform _hips;
    private Transform _chest;
    private Transform _head;
    private Transform _leftArm;
    private Transform _rightArm;

    private Vector3 _hipsBasePos;
    private Quaternion _chestBaseRot;
    private Quaternion _headBaseRot;
    private Quaternion _leftArmBaseRot;
    private Quaternion _rightArmBaseRot;
    private float _phaseOffset;

    private void Start()
    {
        _hips = FindDeep(transform, "Hips");
        _chest = FindDeep(transform, "Chest");
        _head = FindDeep(transform, "Head");
        _leftArm = FindDeep(transform, "LeftArm");
        _rightArm = FindDeep(transform, "RightArm");

        if (_hips != null) _hipsBasePos = _hips.localPosition;
        if (_chest != null) _chestBaseRot = _chest.localRotation;
        if (_head != null) _headBaseRot = _head.localRotation;
        if (_leftArm != null) _leftArmBaseRot = _leftArm.localRotation;
        if (_rightArm != null) _rightArmBaseRot = _rightArm.localRotation;

#if UNITY_6000_3_OR_NEWER
        _phaseOffset = (GetEntityId().GetHashCode() & 255) * 0.05f;
#else
        _phaseOffset = (GetInstanceID() & 255) * 0.05f;
#endif
    }

    private void Update()
    {
        float t = Time.time * breathingSpeed + _phaseOffset;
        float breath = Mathf.Sin(t);
        float sway = Mathf.Sin(t * 0.53f);

        if (_hips != null)
            _hips.localPosition = _hipsBasePos + new Vector3(0f, breath * 0.006f, 0f);

        if (_chest != null)
            _chest.localRotation = _chestBaseRot * Quaternion.Euler(breath * chestPitchAmplitude, sway * 1.1f, 0f);

        if (_head != null)
            _head.localRotation = _headBaseRot * Quaternion.Euler(-breath * 0.8f, sway * headLookAmplitude, 0f);

        if (_leftArm != null)
            _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(breath * armSwingAmplitude, 0f, 0f);

        if (_rightArm != null)
            _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-breath * armSwingAmplitude, 0f, 0f);
    }

    private static Transform FindDeep(Transform root, string targetName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == targetName) return t;
        }
        return null;
    }
}

#if UNITY_EDITOR
public static class MedievalVillagerEditorTools
{
    [MenuItem("Tools/Medieval Villager/Setup Karakter Terpilih")]
    public static void SetupSelected()
    {
        if (Selection.activeGameObject == null)
        {
            EditorUtility.DisplayDialog("Medieval Villager", "Pilih GameObject karakter di Hierarchy terlebih dahulu.", "OK");
            return;
        }
        Undo.RecordObject(Selection.activeGameObject, "Setup Medieval Villager");
        var setup = Selection.activeGameObject.GetComponent<MedievalVillagerSetup>();
        if (setup == null) setup = Undo.AddComponent<MedievalVillagerSetup>(Selection.activeGameObject);
        setup.SetupCharacter();
        EditorUtility.SetDirty(Selection.activeGameObject);
    }

    [MenuItem("Tools/Medieval Villager/Buat Fallback Primitif")]
    public static void CreateFallbackPrimitive()
    {
        GameObject root = new GameObject("MedievalVillager_Fallback");
        Undo.RegisterCreatedObjectUndo(root, "Create Medieval Villager Fallback");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("HDRP/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material MakeMat(string name, string hex)
        {
            Material m = new Material(shader) { name = name };
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                m.color = c;
            return m;
        }

        Material mTunic = MakeMat("M_Linen_Tunic", "#C2A36B");
        Material mTrousers = MakeMat("M_Wool_Trousers", "#5A5044");
        Material mBelt = MakeMat("M_Leather_Belt", "#4A3220");
        Material mBoots = MakeMat("M_Leather_Boots", "#5C3D22");
        Material mSkin = MakeMat("M_Skin", "#DDA982");
        Material mHair = MakeMat("M_Hair", "#3E2A18");

        Transform MakeJoint(string name, Transform parent, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        void AddBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        Transform hips = MakeJoint("Hips", root.transform, new Vector3(0f, 0.94f, 0f));
        Transform spine = MakeJoint("Spine", hips, new Vector3(0f, 0.12f, 0f));
        Transform chest = MakeJoint("Chest", spine, new Vector3(0f, 0.18f, 0f));
        AddBox("Torso_Tunic", chest, new Vector3(0f, -0.08f, 0f), new Vector3(0.36f, 0.50f, 0.22f), mTunic);

        Transform neck = MakeJoint("Neck", chest, new Vector3(0f, 0.21f, 0f));
        Transform head = MakeJoint("Head", neck, new Vector3(0f, 0.07f, 0f));
        AddBox("Head_Skull", head, new Vector3(0f, 0.11f, 0f), new Vector3(0.18f, 0.22f, 0.20f), mSkin);
        AddBox("Head_Hair", head, new Vector3(0f, 0.16f, -0.01f), new Vector3(0.19f, 0.14f, 0.21f), mHair);

        AddBox("Belt_Pouch", hips, new Vector3(0f, 0.04f, 0f), new Vector3(0.35f, 0.07f, 0.23f), mBelt);

        foreach (var pair in new[] { ("Left", 1f), ("Right", -1f) })
        {
            string side = pair.Item1;
            float s = pair.Item2;
            Transform arm = MakeJoint(side + "Arm", chest, new Vector3(0.22f * s, 0.17f, 0f));
            AddBox(side + "UpperArm_Mesh", arm, new Vector3(0f, -0.13f, 0f), new Vector3(0.09f, 0.26f, 0.09f), mTunic);
            Transform lArm = MakeJoint(side + "LowerArm", arm, new Vector3(0f, -0.27f, 0f));
            AddBox(side + "LowerArm_Mesh", lArm, new Vector3(0f, -0.12f, 0f), new Vector3(0.075f, 0.24f, 0.075f), mSkin);
            Transform hand = MakeJoint(side + "Hand", lArm, new Vector3(0f, -0.25f, 0f));
            AddBox(side + "Hand_Mesh", hand, new Vector3(0f, -0.04f, 0f), new Vector3(0.05f, 0.08f, 0.07f), mSkin);

            Transform leg = MakeJoint(side + "Leg", hips, new Vector3(0.105f * s, 0f, 0f));
            AddBox(side + "Thigh_Mesh", leg, new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.44f, 0.14f), mTrousers);
            Transform lLeg = MakeJoint(side + "LowerLeg", leg, new Vector3(0f, -0.44f, 0f));
            AddBox(side + "Shin_Mesh", lLeg, new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.28f, 0.12f), mTrousers);
            Transform foot = MakeJoint(side + "Foot", lLeg, new Vector3(0f, -0.42f, 0f));
            AddBox("Boot_" + side, foot, new Vector3(0f, 0.04f, 0.03f), new Vector3(0.11f, 0.24f, 0.20f), mBoots);
        }

        var setup = root.AddComponent<MedievalVillagerSetup>();
        setup.SetupCharacter();
        Selection.activeGameObject = root;
    }
}
#endif

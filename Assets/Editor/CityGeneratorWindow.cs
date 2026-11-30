using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public class CityGeneratorWindow : EditorWindow
{
    enum Kind { House, Tower, Shop, Tree, Lamp }
    enum District { Park, Downtown, Commercial, Residential }

    [SerializeField] int blocksX = 5;
    [SerializeField] int blocksZ = 5;
    [SerializeField] float blockSize = 56f;
    [SerializeField] float roadWidth = 10f;
    [SerializeField] float sidewalkWidth = 3f;
    [SerializeField] float prefabScale = 1f;
    [SerializeField] int randomSeed = 12;
    [SerializeField] Vector3 cityPosition = Vector3.zero;

    [SerializeField] List<GameObject> houses = new List<GameObject>();
    [SerializeField] List<GameObject> towers = new List<GameObject>();
    [SerializeField] List<GameObject> shops = new List<GameObject>();
    [SerializeField] List<GameObject> trees = new List<GameObject>();
    [SerializeField] List<GameObject> lamps = new List<GameObject>();
    [SerializeField] List<GameObject> vehicles = new List<GameObject>();

    [SerializeField] bool addGround = true;
    [SerializeField] bool addSidewalks = true;
    [SerializeField] bool addRoadMarkings = true;
    [SerializeField] bool addCrosswalks = true;
    [SerializeField] bool addTrees = true;
    [SerializeField] bool addLights = true;
    [SerializeField] bool addParks = true;
    [SerializeField] float parkChance = 0.12f;
    [SerializeField] bool usePlaceholders = true;
    [SerializeField] bool faceStreet = true;
    [SerializeField] int frontDirection = 0;

    [SerializeField] bool addVehicles = true;
    [SerializeField] float vehicleDensity = 0.6f;
    [SerializeField] bool applyLookAfterGenerate = true;

    SerializedObject so;
    Vector2 scroll;

    const string MAT_ROOT = "Assets/CityBuilder";
    const string MAT_DIR = "Assets/CityBuilder/Generated";
    const float ROAD_TOP = 0.055f;
    const float BLOCK_TOP = 0.09f;
    const float WALK_TOP = 0.11f;

    static readonly Dictionary<int, Material> materialCache = new Dictionary<int, Material>();
    static readonly Dictionary<string, Material> roadMaterialCache = new Dictionary<string, Material>();
    static bool warnedNoShader;
    static Texture2D asphaltTex;
    static Texture2D sidewalkTex;

    [MenuItem("Tools/City Builder/Open City Builder")]
    public static void Open()
    {
        var window = GetWindow<CityGeneratorWindow>("City Builder");
        window.minSize = new Vector2(380f, 660f);
        window.Show();
    }

    void OnEnable()
    {
        so = new SerializedObject(this);
    }

    // ------------------------------------------------------------------ GUI

    void OnGUI()
    {
        if (so == null) so = new SerializedObject(this);
        so.Update();
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("Procedural City Builder v3", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Builds roads, sidewalks, districts, trees, lamps and cars. " +
            "Works even with no prefabs (simple placeholder buildings). " +
            "Only cities made by this tool are ever deleted. One Ctrl+Z undoes a whole generation.",
            MessageType.Info);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("City Size", EditorStyles.boldLabel);
        blocksX = EditorGUILayout.IntSlider("Blocks (X)", blocksX, 1, 12);
        blocksZ = EditorGUILayout.IntSlider("Blocks (Z)", blocksZ, 1, 12);
        blockSize = EditorGUILayout.Slider("Block Size", blockSize, 30f, 100f);
        roadWidth = EditorGUILayout.Slider("Road Width", roadWidth, 6f, 18f);
        sidewalkWidth = EditorGUILayout.Slider("Sidewalk Width", sidewalkWidth, 1f, 5f);
        prefabScale = EditorGUILayout.Slider("Prefab Scale", prefabScale, 0.25f, 3f);
        randomSeed = EditorGUILayout.IntField("Random Seed", randomSeed);
        cityPosition = EditorGUILayout.Vector3Field("City Center Position", cityPosition);
        if (blocksX * blocksZ > 64)
            EditorGUILayout.HelpBox("Large city: generation can take a while.", MessageType.Warning);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Your Prefabs (optional, drag several into each list)", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("houses"), new GUIContent("Houses / Villas"), true);
        EditorGUILayout.PropertyField(so.FindProperty("towers"), new GUIContent("Tall Buildings"), true);
        EditorGUILayout.PropertyField(so.FindProperty("shops"), new GUIContent("Shops / Public Buildings"), true);
        EditorGUILayout.PropertyField(so.FindProperty("trees"), new GUIContent("Trees"), true);
        EditorGUILayout.PropertyField(so.FindProperty("lamps"), new GUIContent("Street Lamps"), true);
        EditorGUILayout.PropertyField(so.FindProperty("vehicles"), new GUIContent("Vehicles"), true);
        so.ApplyModifiedProperties();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Auto-fill empty lists from project"))
                AutoFill();
            if (GUILayout.Button("Clear lists"))
            {
                Undo.RecordObject(this, "Clear lists");
                houses.Clear(); towers.Clear(); shops.Clear(); trees.Clear(); lamps.Clear(); vehicles.Clear();
            }
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Details", EditorStyles.boldLabel);
        addGround = EditorGUILayout.Toggle("Ground", addGround);
        addSidewalks = EditorGUILayout.Toggle("Sidewalks", addSidewalks);
        addRoadMarkings = EditorGUILayout.Toggle("Road Markings", addRoadMarkings);
        addCrosswalks = EditorGUILayout.Toggle("Crosswalks", addCrosswalks);
        addTrees = EditorGUILayout.Toggle("Trees", addTrees);
        addLights = EditorGUILayout.Toggle("Street Lamps", addLights);
        addParks = EditorGUILayout.Toggle("Parks (central park + random)", addParks);
        if (addParks) parkChance = EditorGUILayout.Slider("Extra Park Chance", parkChance, 0f, 0.5f);
        usePlaceholders = EditorGUILayout.Toggle("Placeholders if list empty", usePlaceholders);
        faceStreet = EditorGUILayout.Toggle("Buildings face the street", faceStreet);
        frontDirection = EditorGUILayout.Popup("Prefab front side", frontDirection,
            new[] { "+Z (default)", "+X", "-Z", "-X" });

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Vehicles", EditorStyles.boldLabel);
        addVehicles = EditorGUILayout.Toggle("Cars on roads", addVehicles);
        if (addVehicles) vehicleDensity = EditorGUILayout.Slider("Traffic density", vehicleDensity, 0.1f, 1f);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Look and Feel", EditorStyles.boldLabel);
        applyLookAfterGenerate = EditorGUILayout.Toggle("Apply look after generate", applyLookAfterGenerate);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Apply Day Look")) ApplyLook(false, true);
            if (GUILayout.Button("Apply Night Look")) ApplyLook(true, true);
        }
        EditorGUILayout.HelpBox(
            "The look sets sun, sky, ambient light, fog and shadows. On URP projects it also adds a " +
            "post-processing volume (bloom, color grading, vignette). On the built-in pipeline the sky, " +
            "fog and lighting still apply; post-processing needs a post package.",
            MessageType.None);

        EditorGUILayout.Space(12);
        GUI.backgroundColor = new Color(0.55f, 0.85f, 0.60f);
        if (GUILayout.Button("GENERATE CITY", GUILayout.Height(38)))
            GenerateCity();
        GUI.backgroundColor = Color.white;

        if (GUILayout.Button("Remove cities made by this tool"))
            RemoveButton();

        if (GUILayout.Button("Keep selected city (stop tracking it)"))
            ReleaseSelected();

        EditorGUILayout.HelpBox(
            "Cleanup finds cities by a hidden marker component, not by name, so renaming the city or " +
            "creating your own object called GeneratedCity is safe. If you edited a city and want to keep it, " +
            "select it and press \"Keep selected city\": from then on the tool will never delete it.",
            MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------------ cleanup

    static List<GameObject> FindOwnedCities()
    {
        var result = new List<GameObject>();
        GeneratedCityMarker[] markers = Object.FindObjectsByType<GeneratedCityMarker>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (GeneratedCityMarker m in markers)
        {
            if (m == null) continue;
            if (EditorUtility.IsPersistent(m)) continue;
            GameObject go = m.gameObject;
            if (!go.scene.IsValid() || !go.scene.isLoaded) continue;
            if (!result.Contains(go)) result.Add(go);
        }
        return result;
    }

    static void RemoveOwnedCities(List<GameObject> cities)
    {
        foreach (GameObject city in cities)
        {
            if (city != null) Undo.DestroyObjectImmediate(city);
        }
    }

    void RemoveButton()
    {
        List<GameObject> cities = FindOwnedCities();
        if (cities.Count == 0)
        {
            EditorUtility.DisplayDialog("Nothing to remove",
                "No city made by this tool was found in the loaded scenes.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Remove generated cities",
                "This deletes " + cities.Count + " city/cities made by City Builder, including anything you added inside them. " +
                "Your other objects are not touched.", "Remove", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove Generated City");
        RemoveOwnedCities(cities);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkAllScenesDirty();
    }

    void ReleaseSelected()
    {
        int released = 0;
        foreach (GameObject selected in Selection.gameObjects)
        {
            GeneratedCityMarker marker = selected.GetComponentInParent<GeneratedCityMarker>();
            if (marker == null) continue;
            Undo.DestroyObjectImmediate(marker);
            released++;
        }

        EditorUtility.DisplayDialog(released > 0 ? "City kept" : "Nothing selected",
            released > 0
                ? "The selected city is now a normal object. City Builder will not delete it anymore."
                : "Select the city's root object in the Hierarchy first.", "OK");
    }

    // ------------------------------------------------------------------ auto fill

    void AutoFill()
    {
        Undo.RecordObject(this, "Auto-fill prefabs");
        var wasEmpty = new HashSet<List<GameObject>>();
        foreach (List<GameObject> l in new[] { houses, towers, shops, trees, lamps, vehicles })
            if (!HasAny(l)) wasEmpty.Add(l);

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        string[] skip = { "cola", "machine", "road", "fence", "bench", "bridge", "wall", "door", "window",
                          "sign", "hydrant", "trash", "cone", "barrel", "crate", "pillar", "column", "stairs",
                          "roof", "floor", "light_pole", "wire", "cable", "pipe", "antenna", "billboard_part" };

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string lower = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Replace('-', '_');

            bool skipIt = false;
            foreach (string s in skip) if (lower.Contains(s)) { skipIt = true; break; }
            if (skipIt) continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            List<GameObject> target = null;
            if (lower.Contains("lamp") || lower.Contains("streetlight") || lower.Contains("street_light")) target = lamps;
            else if (lower.Contains("tree") || lower.Contains("palm") || lower.Contains("bush")) target = trees;
            else if (lower.Contains("taxi") || lower.Contains("police_car") || lower.Contains("ambulance") ||
                     lower.Contains("car") || lower.Contains("bus") || lower.Contains("truck") ||
                     lower.Contains("van") || lower.Contains("pickup") || lower.Contains("vehicle") ||
                     lower.Contains("scooter") || lower.Contains("motorcycle")) target = vehicles;
            else if (lower.Contains("shop") || lower.Contains("store") || lower.Contains("market") ||
                     lower.Contains("police") || lower.Contains("hospital") || lower.Contains("bank") ||
                     lower.Contains("fire") || lower.Contains("station") || lower.Contains("hotel") ||
                     lower.Contains("office") || lower.Contains("school") || lower.Contains("restaurant") ||
                     lower.Contains("cafe") || lower.Contains("cinema") || lower.Contains("mall") ||
                     lower.Contains("pharmacy") || lower.Contains("bakery") || lower.Contains("garage")) target = shops;
            else if (lower.Contains("skyscraper") || lower.Contains("tower") || lower.Contains("highrise") ||
                     lower.Contains("high_rise") || lower.Contains("building") || lower.Contains("apartment") ||
                     lower.Contains("block")) target = towers;
            else if (lower.Contains("house") || lower.Contains("villa") || lower.Contains("home") ||
                     lower.Contains("cottage") || lower.Contains("residential")) target = houses;

            if (target == null || !wasEmpty.Contains(target)) continue;
            if (target.Count >= 12 || target.Contains(prefab)) continue;
            target.Add(prefab);
        }

        so = new SerializedObject(this);
        Debug.Log("City Builder: auto-fill done. Houses " + houses.Count + ", towers " + towers.Count +
                  ", shops " + shops.Count + ", trees " + trees.Count + ", lamps " + lamps.Count +
                  ", vehicles " + vehicles.Count + ".");
    }

    static bool HasAny(List<GameObject> list)
    {
        foreach (GameObject g in list) if (g != null) return true;
        return false;
    }

    // ------------------------------------------------------------------ generate

    void GenerateCity()
    {
        List<GameObject> existing = FindOwnedCities();
        bool replace = false;

        if (existing.Count > 0)
        {
            int choice = EditorUtility.DisplayDialogComplex("Previous city found",
                "Found " + existing.Count + " city/cities made by this tool. Replacing deletes them, " +
                "including anything you edited inside. Use \"Keep both\" to leave them and build a new one.",
                "Replace", "Cancel", "Keep both");
            if (choice == 1) return;
            replace = choice == 0;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate City");

        Random.State previousRandomState = Random.state;
        try
        {
            if (replace) RemoveOwnedCities(existing);
            Random.InitState(randomSeed);
            BuildCity();
            if (applyLookAfterGenerate) ApplyLook(false, false);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Random.state = previousRandomState;
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
    }

    void BuildCity()
    {
        var root = new GameObject("City");
        Undo.RegisterCreatedObjectUndo(root, "Create Generated City");
        var marker = root.AddComponent<GeneratedCityMarker>();
        marker.generator = "CityBuilder v3";
        marker.createdAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        marker.seed = randomSeed;
        marker.blocksX = blocksX;
        marker.blocksZ = blocksZ;

        float sw = sidewalkWidth;
        float corridor = roadWidth + sw * 2f;
        float pitch = blockSize + corridor;
        float totalX = blocksX * blockSize + (blocksX + 1) * corridor;
        float totalZ = blocksZ * blockSize + (blocksZ + 1) * corridor;
        float startX = -totalX * 0.5f;
        float startZ = -totalZ * 0.5f;

        Transform roads = MakeGroup("Roads", root.transform);
        Transform marks = MakeGroup("Road Markings", root.transform);
        Transform blocksGroup = MakeGroup("Blocks", root.transform);
        Transform walks = MakeGroup("Sidewalks", root.transform);
        Transform buildings = MakeGroup("Buildings", root.transform);
        Transform props = MakeGroup("Trees and Lamps", root.transform);
        Transform parks = MakeGroup("Parks", root.transform);
        Transform cars = MakeGroup("Vehicles", root.transform);

        if (addGround)
            MakePrim(PrimitiveType.Cube, "Ground", root.transform, new Vector3(0f, -0.3f, 0f),
                new Vector3(totalX + 40f, 0.5f, totalZ + 40f), new Color(0.30f, 0.40f, 0.28f));

        var roadXs = new float[blocksX + 1];
        var roadZs = new float[blocksZ + 1];
        for (int k = 0; k <= blocksX; k++) roadXs[k] = startX + corridor * 0.5f + k * pitch;
        for (int k = 0; k <= blocksZ; k++) roadZs[k] = startZ + corridor * 0.5f + k * pitch;

        for (int k = 0; k <= blocksX; k++)
            MakePrim(PrimitiveType.Cube, "Road X " + k, roads, new Vector3(roadXs[k], 0f, 0f),
                new Vector3(roadWidth, 0.11f, totalZ), GetRoadMaterial(roadWidth, totalZ));
        for (int k = 0; k <= blocksZ; k++)
            MakePrim(PrimitiveType.Cube, "Road Z " + k, roads, new Vector3(0f, 0.006f, roadZs[k]),
                new Vector3(totalX, 0.11f, roadWidth), GetRoadMaterial(totalX, roadWidth));

        if (addRoadMarkings)
        {
            for (int k = 0; k <= blocksX; k++) AddDashes(roadXs[k], true, totalZ, roadZs, marks);
            for (int k = 0; k <= blocksZ; k++) AddDashes(roadZs[k], false, totalX, roadXs, marks);
        }

        if (addCrosswalks)
        {
            for (int ix = 0; ix <= blocksX; ix++)
                for (int iz = 0; iz <= blocksZ; iz++)
                    AddCrosswalks(roadXs[ix], roadZs[iz], totalX, totalZ, marks);
        }

        for (int bx = 0; bx < blocksX; bx++)
        {
            EditorUtility.DisplayProgressBar("City Builder", "Building blocks...", (float)bx / blocksX);
            for (int bz = 0; bz < blocksZ; bz++)
            {
                float xb = startX + corridor + bx * pitch;
                float zb = startZ + corridor + bz * pitch;
                BuildBlock(bx, bz, xb, zb, blocksGroup, walks, buildings, props, parks);
            }
        }

        if (addVehicles) AddVehiclesOnRoads(roadXs, roadZs, totalX, totalZ, cars);

        root.transform.position = cityPosition;
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("City Builder: city created (" + blocksX + " x " + blocksZ + " blocks). Ctrl+Z removes it.");
    }

    District GetDistrict(int bx, int bz)
    {
        float cx = (blocksX - 1) * 0.5f;
        float cz = (blocksZ - 1) * 0.5f;
        float dx = (bx - cx) / Mathf.Max(0.5f, cx);
        float dz = (bz - cz) / Mathf.Max(0.5f, cz);
        float d = Mathf.Sqrt(dx * dx + dz * dz);

        bool center = blocksX >= 3 && blocksZ >= 3 &&
                      Mathf.Abs(bx - cx) < 0.01f && Mathf.Abs(bz - cz) < 0.01f;
        if (addParks && center) return District.Park;

        if (d <= 0.55f) return District.Downtown;
        if (addParks && Random.value < parkChance) return District.Park;
        if (d <= 1.05f) return District.Commercial;
        return District.Residential;
    }

    void BuildBlock(int bx, int bz, float xb, float zb, Transform blocksGroup, Transform walks,
                    Transform buildings, Transform props, Transform parks)
    {
        District district = GetDistrict(bx, bz);
        float cx = xb + blockSize * 0.5f;
        float cz = zb + blockSize * 0.5f;
        float sw = sidewalkWidth;

        Color slab;
        switch (district)
        {
            case District.Park: slab = new Color(0.27f, 0.50f, 0.25f); break;
            case District.Downtown: slab = new Color(0.55f, 0.55f, 0.57f); break;
            case District.Commercial: slab = new Color(0.45f, 0.45f, 0.44f); break;
            default: slab = new Color(0.36f, 0.50f, 0.32f); break;
        }
        MakePrim(PrimitiveType.Cube, "Block " + bx + "," + bz + " (" + district + ")", blocksGroup,
            new Vector3(cx, 0.03f, cz), new Vector3(blockSize, 0.12f, blockSize), slab);

        if (addSidewalks)
        {
            float len = blockSize + sw * 2f;
            MakePrim(PrimitiveType.Cube, "Sidewalk", walks, new Vector3(xb - sw * 0.5f, 0.03f, cz), new Vector3(sw, 0.16f, len), GetSidewalkMaterial(sw, len));
            MakePrim(PrimitiveType.Cube, "Sidewalk", walks, new Vector3(xb + blockSize + sw * 0.5f, 0.03f, cz), new Vector3(sw, 0.16f, len), GetSidewalkMaterial(sw, len));
            MakePrim(PrimitiveType.Cube, "Sidewalk", walks, new Vector3(cx, 0.03f, zb - sw * 0.5f), new Vector3(blockSize, 0.16f, sw), GetSidewalkMaterial(blockSize, sw));
            MakePrim(PrimitiveType.Cube, "Sidewalk", walks, new Vector3(cx, 0.03f, zb + blockSize + sw * 0.5f), new Vector3(blockSize, 0.16f, sw), GetSidewalkMaterial(blockSize, sw));
        }

        if (district == District.Park)
            BuildPark(cx, cz, parks);
        else
            BuildLots(bx, bz, xb, zb, district, buildings, props);

        AddSidewalkProps(xb, zb, district, props);
    }

    void BuildLots(int bx, int bz, float xb, float zb, District district, Transform buildings, Transform props)
    {
        int n = district == District.Residential ? 3 : 2;
        float plot = blockSize / n;
        float maxFoot = plot * (district == District.Downtown ? 0.90f : 0.80f);

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                Vector3 center = new Vector3(xb + (i + 0.5f) * plot, 0f, zb + (j + 0.5f) * plot);
                float ox = i - (n - 1) * 0.5f;
                float oz = j - (n - 1) * 0.5f;

                // middle plot of a residential block becomes a small garden
                if (n == 3 && i == 1 && j == 1)
                {
                    if (addTrees) PlaceKind(Kind.Tree, center, Random.Range(0f, 360f), 8f, BLOCK_TOP, props);
                    continue;
                }

                Kind kind = ChooseKind(district);
                float yaw = Random.Range(0, 4) * 90f;
                if (faceStreet)
                {
                    float dirx = 0f, dirz = 0f;
                    bool pickX = Mathf.Abs(ox) > Mathf.Abs(oz) + 0.01f ||
                                 (Mathf.Abs(Mathf.Abs(ox) - Mathf.Abs(oz)) <= 0.01f && ((bx + bz + i + j) % 2 == 0));
                    if (pickX) dirx = ox >= 0f ? 1f : -1f; else dirz = oz >= 0f ? 1f : -1f;
                    yaw = Mathf.Atan2(dirx, dirz) * Mathf.Rad2Deg;
                }
                yaw += frontDirection * 90f;

                PlaceKind(kind, center, yaw, maxFoot, BLOCK_TOP, buildings);
            }
        }
    }

    Kind ChooseKind(District district)
    {
        float r = Random.value;
        switch (district)
        {
            case District.Downtown:
                return r < 0.82f ? Kind.Tower : Kind.Shop;
            case District.Commercial:
                if (r < 0.45f) return Kind.Shop;
                if (r < 0.72f) return Kind.Tower;
                return Kind.House;
            default:
                return r < 0.93f ? Kind.House : Kind.Shop;
        }
    }

    void BuildPark(float cx, float cz, Transform parks)
    {
        float b = blockSize;
        Color path = new Color(0.72f, 0.64f, 0.48f);
        MakePrim(PrimitiveType.Cube, "Path", parks, new Vector3(cx, 0.095f, cz), new Vector3(3f, 0.02f, b * 0.92f), path);
        MakePrim(PrimitiveType.Cube, "Path", parks, new Vector3(cx, 0.095f, cz), new Vector3(b * 0.92f, 0.02f, 3f), path);

        // fountain
        MakePrim(PrimitiveType.Cylinder, "Fountain Basin", parks, new Vector3(cx, BLOCK_TOP + 0.15f, cz), new Vector3(9f, 0.15f, 9f), new Color(0.65f, 0.65f, 0.65f));
        MakePrim(PrimitiveType.Cylinder, "Fountain Water", parks, new Vector3(cx, BLOCK_TOP + 0.31f, cz), new Vector3(7.6f, 0.02f, 7.6f), new Color(0.25f, 0.55f, 0.80f));
        MakePrim(PrimitiveType.Cylinder, "Fountain Column", parks, new Vector3(cx, BLOCK_TOP + 1.0f, cz), new Vector3(1.1f, 1.0f, 1.1f), new Color(0.70f, 0.70f, 0.70f));

        // benches
        Color wood = new Color(0.45f, 0.30f, 0.18f);
        float[] bs = { -1f, 1f };
        foreach (float sx in bs)
            foreach (float sz in bs)
            {
                MakePrim(PrimitiveType.Cube, "Bench", parks, new Vector3(cx + sx * 3.4f, BLOCK_TOP + 0.4f, cz + sz * 13f), new Vector3(0.8f, 0.7f, 2.6f), wood);
                MakePrim(PrimitiveType.Cube, "Bench", parks, new Vector3(cx + sz * 13f, BLOCK_TOP + 0.4f, cz + sx * 3.4f), new Vector3(2.6f, 0.7f, 0.8f), wood);
            }

        if (!addTrees) return;
        int target = 16;
        int tries = 0;
        int placed = 0;
        float half = b * 0.44f;
        while (placed < target && tries < 80)
        {
            tries++;
            float px = Random.Range(-half, half);
            float pz = Random.Range(-half, half);
            if (Mathf.Abs(px) < 4f || Mathf.Abs(pz) < 4f) continue;   // keep paths free
            if (px * px + pz * pz < 12f * 12f) continue;               // keep fountain free
            PlaceKind(Kind.Tree, new Vector3(cx + px, 0f, cz + pz), Random.Range(0f, 360f), 9f, BLOCK_TOP, parks);
            placed++;
        }
    }

    void AddSidewalkProps(float xb, float zb, District district, Transform props)
    {
        if (!addLights && !addTrees) return;

        float sw = sidewalkWidth;
        float top = addSidewalks ? WALK_TOP : BLOCK_TOP;
        int m = Mathf.Max(2, Mathf.RoundToInt(blockSize / 24f));
        float step = blockSize / m;

        for (int edge = 0; edge < 4; edge++)
        {
            float dx = edge == 0 ? -1f : edge == 1 ? 1f : 0f;
            float dz = edge == 2 ? -1f : edge == 3 ? 1f : 0f;
            float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;

            for (int k = 0; k < m; k++)
            {
                for (int what = 0; what < 2; what++)
                {
                    float t = (k + (what == 0 ? 0.25f : 0.75f)) * step;
                    Vector3 p;
                    if (edge == 0) p = new Vector3(xb - sw * 0.5f, 0f, zb + t);
                    else if (edge == 1) p = new Vector3(xb + blockSize + sw * 0.5f, 0f, zb + t);
                    else if (edge == 2) p = new Vector3(xb + t, 0f, zb - sw * 0.5f);
                    else p = new Vector3(xb + t, 0f, zb + blockSize + sw * 0.5f);

                    if (what == 0 && addLights)
                        PlaceKind(Kind.Lamp, p, yaw, 3.5f, top, props);
                    else if (what == 1 && addTrees && district != District.Downtown)
                        PlaceKind(Kind.Tree, p, Random.Range(0f, 360f), 6f, top, props);
                }
            }
        }
    }

    // ------------------------------------------------------------------ vehicles

    void AddVehiclesOnRoads(float[] roadXs, float[] roadZs, float totalX, float totalZ, Transform parent)
    {
        int maxCars = Mathf.Max(2, blocksX * blocksZ);
        int placed = 0;
        float lane = roadWidth * 0.25f;
        float margin = roadWidth * 0.5f + 6f;

        // vertical roads (run along Z)
        for (int k = 0; k < roadXs.Length && placed < maxCars; k++)
            for (int s = 0; s < roadZs.Length - 1 && placed < maxCars; s++)
            {
                if (Random.value > vehicleDensity) continue;
                float z0 = roadZs[s] + margin;
                float z1 = roadZs[s + 1] - margin;
                if (z1 - z0 < 8f) continue;
                int side = Random.value < 0.5f ? 1 : -1;
                Vector3 pos = new Vector3(roadXs[k] + side * lane, ROAD_TOP, Random.Range(z0, z1));
                PlaceVehicle(pos, side > 0 ? 0f : 180f, parent);
                placed++;
            }

        // horizontal roads (run along X)
        for (int k = 0; k < roadZs.Length && placed < maxCars * 2; k++)
            for (int s = 0; s < roadXs.Length - 1 && placed < maxCars * 2; s++)
            {
                if (Random.value > vehicleDensity * 0.8f) continue;
                float x0 = roadXs[s] + margin;
                float x1 = roadXs[s + 1] - margin;
                if (x1 - x0 < 8f) continue;
                int side = Random.value < 0.5f ? 1 : -1;
                Vector3 pos = new Vector3(Random.Range(x0, x1), ROAD_TOP, roadZs[k] + side * lane);
                PlaceVehicle(pos, side > 0 ? 90f : -90f, parent);
                placed++;
            }
    }

    void PlaceVehicle(Vector3 pos, float yaw, Transform parent)
    {
        GameObject prefab = Pick(vehicles);
        if (prefab != null)
        {
            GameObject instance = null;
            try { instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); }
            catch { instance = null; }
            if (instance == null) instance = Object.Instantiate(prefab);
            if (instance == null) return;

            Undo.RegisterCreatedObjectUndo(instance, "Place Vehicle");
            instance.transform.SetParent(parent, false);
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.position = pos;

            Bounds bounds;
            if (TryGetBounds(instance, out bounds))
            {
                float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
                float maxLen = roadWidth * 0.9f;
                if (footprint > 0.0001f && footprint > maxLen)
                    instance.transform.localScale *= maxLen / footprint;
                if (TryGetBounds(instance, out bounds))
                    instance.transform.position += new Vector3(pos.x - bounds.center.x, pos.y - bounds.min.y, pos.z - bounds.center.z);
            }
            return;
        }

        if (!usePlaceholders) return;
        BuildPlaceholderCar(pos, yaw, parent);
    }

    static readonly Color[] carColors =
    {
        new Color(0.75f, 0.12f, 0.10f), new Color(0.15f, 0.30f, 0.65f), new Color(0.90f, 0.90f, 0.92f),
        new Color(0.12f, 0.12f, 0.14f), new Color(0.85f, 0.70f, 0.10f), new Color(0.55f, 0.58f, 0.60f),
        new Color(0.20f, 0.50f, 0.30f)
    };

    void BuildPlaceholderCar(Vector3 pos, float yaw, Transform parent)
    {
        var car = new GameObject("Car (placeholder)");
        Undo.RegisterCreatedObjectUndo(car, "Create Placeholder Car");
        car.transform.SetParent(parent, false);
        car.transform.position = pos;
        car.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Color body = carColors[Random.Range(0, carColors.Length)];
        Color glass = new Color(0.20f, 0.28f, 0.36f);
        Color tire = new Color(0.10f, 0.10f, 0.11f);

        MakePrim(PrimitiveType.Cube, "Body", car.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 0.65f, 4.2f), body);
        MakePrim(PrimitiveType.Cube, "Cabin", car.transform, new Vector3(0f, 1.1f, -0.3f), new Vector3(1.6f, 0.55f, 2.1f), glass);
        foreach (float wx in new[] { -0.8f, 0.8f })
            foreach (float wz in new[] { -1.4f, 1.4f })
            {
                GameObject wheel = MakePrim(PrimitiveType.Cylinder, "Wheel", car.transform,
                    new Vector3(wx, 0.3f, wz), new Vector3(0.6f, 0.15f, 0.6f), tire);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
    }

    // ------------------------------------------------------------------ markings

    void AddDashes(float coordinate, bool alongZ, float length, float[] crossRoads, Transform parent)
    {
        Color paint = new Color(0.90f, 0.88f, 0.72f);
        int count = Mathf.FloorToInt(length / 8f);
        float clear = roadWidth * 0.5f + 4f;

        for (int i = 0; i < count; i++)
        {
            float along = -length * 0.5f + i * 8f + 4f;
            bool nearCrossing = false;
            foreach (float c in crossRoads)
                if (Mathf.Abs(along - c) < clear) { nearCrossing = true; break; }
            if (nearCrossing) continue;

            Vector3 pos = alongZ ? new Vector3(coordinate, 0.066f, along) : new Vector3(along, 0.072f, coordinate);
            Vector3 size = alongZ ? new Vector3(0.18f, 0.02f, 3.2f) : new Vector3(3.2f, 0.02f, 0.18f);
            MakePrim(PrimitiveType.Cube, "Lane Marking", parent, pos, size, paint);
        }
    }

    void AddCrosswalks(float cx, float cz, float totalX, float totalZ, Transform parent)
    {
        Color paint = new Color(0.92f, 0.92f, 0.90f);
        float arm = roadWidth * 0.5f + 2.2f;
        float lo = -roadWidth * 0.5f + 1f;
        float hi = roadWidth * 0.5f - 0.9f;

        for (int s = -1; s <= 1; s += 2)
        {
            float z = cz + s * arm;
            if (Mathf.Abs(z) + 1.3f <= totalZ * 0.5f)
                for (float o = lo; o <= hi; o += 1.5f)
                    MakePrim(PrimitiveType.Cube, "Crosswalk", parent, new Vector3(cx + o, 0.072f, z), new Vector3(0.8f, 0.02f, 2.4f), paint);

            float x = cx + s * arm;
            if (Mathf.Abs(x) + 1.3f <= totalX * 0.5f)
                for (float o = lo; o <= hi; o += 1.5f)
                    MakePrim(PrimitiveType.Cube, "Crosswalk", parent, new Vector3(x, 0.078f, cz + o), new Vector3(2.4f, 0.02f, 0.8f), paint);
        }
    }

    // ------------------------------------------------------------------ placing objects

    List<GameObject> ListFor(Kind kind)
    {
        switch (kind)
        {
            case Kind.House: return houses;
            case Kind.Tower: return towers;
            case Kind.Shop: return shops;
            case Kind.Tree: return trees;
            default: return lamps;
        }
    }

    static GameObject Pick(List<GameObject> list)
    {
        if (list == null) return null;
        var valid = new List<GameObject>();
        foreach (GameObject g in list) if (g != null) valid.Add(g);
        if (valid.Count == 0) return null;
        return valid[Random.Range(0, valid.Count)];
    }

    GameObject PlaceKind(Kind kind, Vector3 center, float yaw, float maxFoot, float groundY, Transform parent)
    {
        GameObject prefab = Pick(ListFor(kind));
        if (prefab != null) return PlacePrefab(prefab, kind, center, yaw, maxFoot, groundY, parent);
        if (usePlaceholders) return BuildPlaceholder(kind, center, yaw, maxFoot, groundY, parent);
        return null;
    }

    GameObject PlacePrefab(GameObject prefab, Kind kind, Vector3 center, float yaw, float maxFoot,
                           float groundY, Transform parent)
    {
        GameObject instance = null;
        try { instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); }
        catch { instance = null; }
        if (instance == null) instance = Object.Instantiate(prefab);
        if (instance == null) return null;

        Undo.RegisterCreatedObjectUndo(instance, "Place City Object");
        instance.transform.SetParent(parent, false);
        float baseScale = (kind == Kind.House || kind == Kind.Tower || kind == Kind.Shop) ? prefabScale : 1f;
        instance.transform.localScale = prefab.transform.localScale * baseScale;
        instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        instance.transform.position = center;

        float targetHeight = 0f;
        if (kind == Kind.Tree) targetHeight = Random.Range(5f, 8f);
        else if (kind == Kind.Lamp) targetHeight = 6.5f;

        Bounds bounds;
        if (!TryGetBounds(instance, out bounds)) return instance;

        float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
        float height = bounds.size.y;
        float f = 1f;

        if (targetHeight > 0f && height > 0.0001f) f = targetHeight / height;
        if (maxFoot > 0f && footprint > 0.0001f)
        {
            if (footprint * f > maxFoot) f = maxFoot / footprint;
            else if (targetHeight <= 0f && footprint < maxFoot * 0.3f) f = maxFoot * 0.5f / footprint;
        }

        if (Mathf.Abs(f - 1f) > 0.001f)
        {
            instance.transform.localScale *= f;
            TryGetBounds(instance, out bounds);
        }

        instance.transform.position += new Vector3(center.x - bounds.center.x, groundY - bounds.min.y, center.z - bounds.center.z);
        return instance;
    }

    static bool TryGetBounds(GameObject go, out Bounds bounds)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        bounds = new Bounds(go.transform.position, Vector3.one);
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    static readonly Color[] wallColors =
    {
        new Color(0.90f, 0.85f, 0.74f), new Color(0.82f, 0.62f, 0.50f),
        new Color(0.85f, 0.80f, 0.60f), new Color(0.78f, 0.80f, 0.84f), new Color(0.92f, 0.92f, 0.90f),
        new Color(0.88f, 0.72f, 0.55f), new Color(0.72f, 0.55f, 0.45f), new Color(0.60f, 0.70f, 0.75f)
    };
    static readonly Color[] roofColors =
    {
        new Color(0.55f, 0.22f, 0.18f), new Color(0.30f, 0.30f, 0.34f), new Color(0.40f, 0.28f, 0.20f),
        new Color(0.45f, 0.16f, 0.14f), new Color(0.35f, 0.35f, 0.38f)
    };
    static readonly Color[] glassColors =
    {
        new Color(0.30f, 0.45f, 0.60f), new Color(0.35f, 0.50f, 0.55f),
        new Color(0.25f, 0.32f, 0.42f), new Color(0.50f, 0.58f, 0.66f)
    };
    static readonly Color[] shopColors =
    {
        new Color(0.80f, 0.30f, 0.25f), new Color(0.25f, 0.55f, 0.70f),
        new Color(0.85f, 0.65f, 0.20f), new Color(0.35f, 0.65f, 0.40f)
    };

    static Color PickColor(Color[] set) { return set[Random.Range(0, set.Length)]; }

    GameObject BuildPlaceholder(Kind kind, Vector3 center, float yaw, float maxFoot, float groundY, Transform parent)
    {
        var obj = new GameObject(kind + " (placeholder)");
        Undo.RegisterCreatedObjectUndo(obj, "Create Placeholder");
        obj.transform.SetParent(parent, false);
        obj.transform.position = new Vector3(center.x, groundY, center.z);

        float s = Mathf.Max(0.4f, prefabScale);
        float f = maxFoot * Random.Range(0.62f, 0.85f);

        switch (kind)
        {
            case Kind.House:
            {
                float h = Random.Range(4f, 6.5f) * s;
                Color wall = PickColor(wallColors);
                MakePrim(PrimitiveType.Cube, "Body", obj.transform, new Vector3(0f, h * 0.5f, 0f), new Vector3(f, h, f * 0.85f), wall);
                MakePrim(PrimitiveType.Cube, "Roof", obj.transform, new Vector3(0f, h + 0.4f, 0f), new Vector3(f * 1.08f, 0.8f, f * 0.95f), PickColor(roofColors));
                MakePrim(PrimitiveType.Cube, "Door", obj.transform, new Vector3(0f, 1f, f * 0.425f + 0.02f), new Vector3(1.2f, 2f, 0.1f), new Color(0.25f, 0.17f, 0.12f));
                // front windows
                Color win = new Color(0.35f, 0.50f, 0.62f);
                for (int wx = -1; wx <= 1; wx++)
                    MakePrim(PrimitiveType.Cube, "Window", obj.transform,
                        new Vector3(wx * f * 0.30f, h * 0.58f, f * 0.425f + 0.03f),
                        new Vector3(Mathf.Max(0.6f, f * 0.14f), Mathf.Max(0.8f, h * 0.20f), 0.06f), win);
                // chimney
                if (Random.value < 0.6f)
                    MakePrim(PrimitiveType.Cube, "Chimney", obj.transform,
                        new Vector3(f * 0.28f, h + 1.2f, -f * 0.2f), new Vector3(0.7f, 1.6f, 0.7f), new Color(0.45f, 0.30f, 0.25f));
                break;
            }
            case Kind.Tower:
            {
                bool tall = maxFoot > blockSize * 0.4f;
                float h = (tall ? Random.Range(30f, 80f) : Random.Range(18f, 40f)) * s;
                Color body = PickColor(glassColors);
                MakePrim(PrimitiveType.Cube, "Body", obj.transform, new Vector3(0f, h * 0.5f, 0f), new Vector3(f, h, f), body);
                // slightly lighter upper section for variety
                float h2 = h * Random.Range(0.15f, 0.3f);
                MakePrim(PrimitiveType.Cube, "Upper", obj.transform, new Vector3(0f, h + h2 * 0.5f, 0f),
                    new Vector3(f * 0.82f, h2, f * 0.82f), Color.Lerp(body, Color.white, 0.25f));
                MakePrim(PrimitiveType.Cube, "Top", obj.transform, new Vector3(0f, h + h2 + 1f, 0f), new Vector3(f * 0.5f, 2f, f * 0.5f), new Color(0.35f, 0.35f, 0.38f));
                // roof props: AC unit and antenna
                MakePrim(PrimitiveType.Cube, "Roof AC", obj.transform,
                    new Vector3(f * 0.2f, h + h2 + 2.4f, f * 0.15f), new Vector3(1.6f, 0.9f, 1.2f), new Color(0.55f, 0.56f, 0.58f));
                if (tall)
                    MakePrim(PrimitiveType.Cylinder, "Antenna", obj.transform,
                        new Vector3(0f, h + h2 + 5f, 0f), new Vector3(0.15f, 3f, 0.15f), new Color(0.25f, 0.25f, 0.28f));
                break;
            }
            case Kind.Shop:
            {
                float h = 5f * s;
                MakePrim(PrimitiveType.Cube, "Body", obj.transform, new Vector3(0f, h * 0.5f, 0f), new Vector3(f * 1.1f, h, f * 0.9f), PickColor(wallColors));
                MakePrim(PrimitiveType.Cube, "Awning", obj.transform, new Vector3(0f, 3.2f, f * 0.45f + 0.8f), new Vector3(f * 1.0f, 0.25f, 1.8f), PickColor(shopColors));
                MakePrim(PrimitiveType.Cube, "Glass", obj.transform, new Vector3(0f, 1.6f, f * 0.45f + 0.03f), new Vector3(f * 0.8f, 2.2f, 0.08f), new Color(0.40f, 0.55f, 0.65f));
                MakePrim(PrimitiveType.Cube, "Sign", obj.transform, new Vector3(0f, 4.2f, f * 0.45f + 0.1f), new Vector3(f * 0.6f, 0.9f, 0.15f), PickColor(shopColors));
                break;
            }
            case Kind.Tree:
            {
                float k = Random.Range(0.8f, 1.3f);
                MakePrim(PrimitiveType.Cylinder, "Trunk", obj.transform, new Vector3(0f, 1.5f * k, 0f), new Vector3(0.5f, 1.5f * k, 0.5f), new Color(0.40f, 0.28f, 0.18f));
                MakePrim(PrimitiveType.Sphere, "Crown", obj.transform, new Vector3(0f, 4.2f * k, 0f), new Vector3(4f * k, 4f * k, 4f * k), new Color(0.20f, Random.Range(0.45f, 0.60f), 0.22f));
                break;
            }
            default:
            {
                Color metal = new Color(0.22f, 0.23f, 0.25f);
                MakePrim(PrimitiveType.Cylinder, "Pole", obj.transform, new Vector3(0f, 3.2f, 0f), new Vector3(0.18f, 3.2f, 0.18f), metal);
                MakePrim(PrimitiveType.Cube, "Arm", obj.transform, new Vector3(0f, 6.4f, 0.6f), new Vector3(0.12f, 0.12f, 1.2f), metal);
                MakePrim(PrimitiveType.Cube, "Head", obj.transform, new Vector3(0f, 6.3f, 1.2f), new Vector3(0.4f, 0.2f, 0.6f), new Color(0.95f, 0.90f, 0.65f));
                break;
            }
        }

        obj.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return obj;
    }

    // ------------------------------------------------------------------ primitives and materials

    Transform MakeGroup(string name, Transform parent)
    {
        var group = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(group, "Create City Group");
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    GameObject MakePrim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
    {
        GameObject obj = MakePrimBare(type, name, parent, localPos, localScale);
        var renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            Material material = GetMaterial(color);
            if (material != null) renderer.sharedMaterial = material;
        }
        return obj;
    }

    GameObject MakePrim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material)
    {
        GameObject obj = MakePrimBare(type, name, parent, localPos, localScale);
        var renderer = obj.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        return obj;
    }

    static GameObject MakePrimBare(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(obj, "Create City Geometry");
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;
        return obj;
    }

    static Shader FindLitShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("HDRP/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null && !warnedNoShader)
        {
            Debug.LogWarning("City Builder: no usable shader found, geometry keeps Unity's default material.");
            warnedNoShader = true;
        }
        return shader;
    }

    // Materials are saved as real assets so the city still looks right after you save and reopen the scene.
    static Material GetMaterial(Color color)
    {
        int key = (Mathf.RoundToInt(color.r * 255f) << 16)
                | (Mathf.RoundToInt(color.g * 255f) << 8)
                | Mathf.RoundToInt(color.b * 255f);

        Material cached;
        if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

        string path = MAT_DIR + "/CityBuilder_" + key.ToString("X6") + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = FindLitShader();
            if (shader == null) return null;

            EnsureFolders();
            material = new Material(shader);
            material.name = "CityBuilder_" + key.ToString("X6");
            material.color = new Color(Mathf.Round(color.r * 255f) / 255f, Mathf.Round(color.g * 255f) / 255f, Mathf.Round(color.b * 255f) / 255f, 1f);
            AssetDatabase.CreateAsset(material, path);
        }

        materialCache[key] = material;
        return material;
    }

    // ------------------------------------------------------------------ road and sidewalk textures

    static void EnsureTextures()
    {
        EnsureFolders();
        if (asphaltTex == null)
            asphaltTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MAT_DIR + "/CityBuilder_Asphalt.png");
        if (asphaltTex == null)
        {
            asphaltTex = MakeAsphaltTexture();
            SaveTexture(asphaltTex, MAT_DIR + "/CityBuilder_Asphalt.png");
        }
        if (sidewalkTex == null)
            sidewalkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MAT_DIR + "/CityBuilder_Sidewalk.png");
        if (sidewalkTex == null)
        {
            sidewalkTex = MakeSidewalkTexture();
            SaveTexture(sidewalkTex, MAT_DIR + "/CityBuilder_Sidewalk.png");
        }
    }

    static Texture2D MakeAsphaltTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var rand = new System.Random(777);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = 0.155f + (float)(rand.NextDouble() - 0.5) * 0.055f;
                // a few lighter speckles, like worn asphalt
                if (rand.NextDouble() < 0.012) v += 0.08f;
                if (rand.NextDouble() < 0.008) v -= 0.05f;
                tex.SetPixel(x, y, new Color(v, v, v * 1.06f));
            }
        tex.Apply(false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.name = "CityBuilder_Asphalt";
        return tex;
    }

    static Texture2D MakeSidewalkTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var rand = new System.Random(888);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = 0.60f + (float)(rand.NextDouble() - 0.5) * 0.05f;
                // expansion joint lines around the tile border
                if (x < 2 || y < 2) v = 0.44f;
                tex.SetPixel(x, y, new Color(v, v, v * 0.98f));
            }
        tex.Apply(false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.name = "CityBuilder_Sidewalk";
        return tex;
    }

    static void SaveTexture(Texture2D tex, string path)
    {
        byte[] png = tex.EncodeToPNG();
        System.IO.File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path);
        var loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (loaded != null)
        {
            if (tex.name.Contains("Asphalt")) asphaltTex = loaded;
            else sidewalkTex = loaded;
        }
    }

    static Material GetTiledMaterial(string label, Texture2D tex, Color tint, float tilesX, float tilesZ, float smoothness)
    {
        string key = label + "_" + Mathf.RoundToInt(tilesX * 2f) + "x" + Mathf.RoundToInt(tilesZ * 2f);
        Material cached;
        if (roadMaterialCache.TryGetValue(key, out cached) && cached != null) return cached;

        string path = MAT_DIR + "/CityBuilder_" + key + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = FindLitShader();
            if (shader == null) return null;
            EnsureFolders();
            material = new Material(shader);
            material.name = "CityBuilder_" + key;
            material.color = tint;
            material.mainTexture = tex;
            material.mainTextureScale = new Vector2(tilesX, tilesZ);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
        }
        roadMaterialCache[key] = material;
        return material;
    }

    static Material GetRoadMaterial(float width, float length)
    {
        EnsureTextures();
        // one asphalt tile every 4 meters
        return GetTiledMaterial("Road", asphaltTex, new Color(0.9f, 0.9f, 0.9f),
            Mathf.Max(1f, width / 4f), Mathf.Max(1f, length / 4f), 0.12f);
    }

    static Material GetSidewalkMaterial(float width, float length)
    {
        EnsureTextures();
        // one concrete tile every 1.5 meters
        return GetTiledMaterial("Walk", sidewalkTex, Color.white,
            Mathf.Max(1f, width / 1.5f), Mathf.Max(1f, length / 1.5f), 0.08f);
    }

    // ------------------------------------------------------------------ look and feel

    float CityDiagonal()
    {
        float corridor = roadWidth + sidewalkWidth * 2f;
        float tx = blocksX * blockSize + (blocksX + 1) * corridor;
        float tz = blocksZ * blockSize + (blocksZ + 1) * corridor;
        return Mathf.Sqrt(tx * tx + tz * tz);
    }

    Light FindOrCreateSun()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Light l in lights)
            if (l != null && l.type == LightType.Directional) return l;

        var go = new GameObject("Sun");
        Undo.RegisterCreatedObjectUndo(go, "Create Sun");
        var sun = go.AddComponent<Light>();
        sun.type = LightType.Directional;
        return sun;
    }

    Material GetSkyboxMaterial(bool night)
    {
        string name = night ? "CityBuilder_SkyNight" : "CityBuilder_SkyDay";
        string path = MAT_DIR + "/" + name + ".mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (sky == null)
        {
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return null;
            EnsureFolders();
            sky = new Material(shader);
            sky.name = name;
            AssetDatabase.CreateAsset(sky, path);
        }

        if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", night ? 0.6f : 0.9f);
        if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", night ? 0.18f : 1.25f);
        if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", night ? new Color(0.15f, 0.2f, 0.35f) : new Color(0.55f, 0.65f, 0.8f));
        return sky;
    }

    void ApplyLook(bool night, bool showDialog)
    {
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(night ? "City Night Look" : "City Day Look");

        // --- sun
        Light sun = FindOrCreateSun();
        Undo.RecordObject(sun, "City Look");
        if (!night)
        {
            sun.color = new Color(1f, 0.956f, 0.84f);
            sun.intensity = 1.15f;
            sun.shadowStrength = 0.82f;
            sun.transform.rotation = Quaternion.Euler(48f, -142f, 0f);
        }
        else
        {
            sun.color = new Color(0.55f, 0.65f, 0.92f);
            sun.intensity = 0.18f;
            sun.shadowStrength = 0.9f;
            sun.transform.rotation = Quaternion.Euler(38f, -60f, 0f);
        }
        sun.shadows = LightShadows.Soft;

        // --- sky + ambient
        if (!night)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.70f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.82f, 0.84f, 0.82f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.43f, 0.38f);
        }
        else
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.06f, 0.08f, 0.16f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.12f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.05f);
        }
        RenderSettings.ambientIntensity = 1f;

        Material sky = GetSkyboxMaterial(night);
        if (sky != null) RenderSettings.skybox = sky;

        // --- fog
        float diag = CityDiagonal();
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        if (!night)
        {
            RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.88f);
            RenderSettings.fogStartDistance = diag * 0.45f;
            RenderSettings.fogEndDistance = diag * 1.3f;
        }
        else
        {
            RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.12f);
            RenderSettings.fogStartDistance = diag * 0.30f;
            RenderSettings.fogEndDistance = diag * 0.95f;
        }

        // --- shadows
        QualitySettings.shadowDistance = Mathf.Max(160f, diag * 0.6f);

        // --- lamp heads glow at night (placeholder lamps share one material)
        Material lampHead = GetMaterial(new Color(0.95f, 0.90f, 0.65f));
        if (lampHead != null)
        {
            lampHead.EnableKeyword("_EMISSION");
            lampHead.SetColor("_EmissionColor", night ? new Color(1f, 0.8f, 0.35f) * 1.8f : Color.black);
        }

        DynamicGI.UpdateEnvironment();

        // --- post-processing
        string postResult = ApplyPost(night);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        if (showDialog)
            EditorUtility.DisplayDialog(night ? "Night look applied" : "Day look applied",
                "Sun, sky, ambient light, fog and shadows are set. " + postResult, "OK");
        else
            Debug.Log("City Builder: " + (night ? "night" : "day") + " look applied. " + postResult);
    }

    // Post-processing without compile-time dependency: URP Volume via reflection.
    // Returns a short human-readable result.
    static string ApplyPost(bool night)
    {
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        bool urp = rp != null && rp.GetType().Name.Contains("Universal");
        if (!urp)
            return rp == null
                ? "Built-in pipeline: post-processing skipped (no URP). Install Post Processing or URP for bloom and color grading."
                : "Render pipeline " + rp.GetType().Name + ": post-processing not set up by the tool.";

        try
        {
            System.Reflection.Assembly urpAsm = null;
            System.Reflection.Assembly coreAsm = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name == "Unity.RenderPipelines.Universal.Runtime") urpAsm = asm;
                if (asm.GetName().Name == "Unity.RenderPipelines.Core.Runtime") coreAsm = asm;
            }
            if (urpAsm == null || coreAsm == null) return "URP assemblies not found; post-processing skipped.";

            System.Type volumeType = coreAsm.GetType("UnityEngine.Rendering.Volume");
            System.Type profileType = coreAsm.GetType("UnityEngine.Rendering.VolumeProfile");
            if (volumeType == null || profileType == null) return "URP Volume types not found; post-processing skipped.";

            EnsureFolders();
            string path = MAT_DIR + (night ? "/CityBuilder_PostNight.asset" : "/CityBuilder_PostDay.asset");
            var profile = AssetDatabase.LoadAssetAtPath(path, profileType);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance(profileType);
                AssetDatabase.CreateAsset(profile, path);
            }

            var addMethod = profileType.GetMethods()
                .FirstOrDefault(m => m.Name == "Add" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);

            // effect type name, then per-field values
            SetUrpEffect(urpAsm, profile, profileType, addMethod, "Bloom", night
                ? new[] { new[] { "intensity", "1.1" }, new[] { "threshold", "0.8" }, new[] { "scatter", "0.7" } }
                : new[] { new[] { "intensity", "0.45" }, new[] { "threshold", "1.0" }, new[] { "scatter", "0.6" } });
            SetUrpEffect(urpAsm, profile, profileType, addMethod, "ColorAdjustments",
                new[] { new[] { "postExposure", night ? "-0.15" : "0.15" }, new[] { "contrast", "12" }, new[] { "saturation", night ? "-6" : "14" } });
            SetUrpEffect(urpAsm, profile, profileType, addMethod, "Vignette",
                new[] { new[] { "intensity", night ? "0.24" : "0.16" } });
            SetUrpEffectEnum(urpAsm, profile, profileType, addMethod, "Tonemapping", "mode", "ACES");

            // volume object in scene
            var volGo = GameObject.Find("City Post Volume");
            if (volGo == null)
            {
                volGo = new GameObject("City Post Volume");
                Undo.RegisterCreatedObjectUndo(volGo, "Create Post Volume");
            }
            var vol = volGo.GetComponent(volumeType);
            if (vol == null) vol = Undo.AddComponent(volGo, volumeType);
            Undo.RecordObject((Object)vol, "City Post Volume");
            var isGlobalField = volumeType.GetField("isGlobal");
            if (isGlobalField != null) isGlobalField.SetValue(vol, true);
            else { var gp = volumeType.GetProperty("isGlobal"); if (gp != null) gp.SetValue(vol, true, null); }
            var sp = volumeType.GetProperty("sharedProfile");
            if (sp != null) sp.SetValue(vol, profile, null);
            else { var pf = volumeType.GetField("profile"); if (pf != null) pf.SetValue(vol, profile); }

            // make sure the main camera renders post-processing in URP
            if (Camera.main != null)
            {
                var dataType = urpAsm.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                if (dataType != null)
                {
                    var data = Camera.main.GetComponent(dataType);
                    if (data == null) data = Undo.AddComponent(Camera.main.gameObject, dataType);
                    var prop = dataType.GetProperty("renderPostProcessing");
                    if (prop != null) { Undo.RecordObject((Object)data, "Enable Post"); prop.SetValue(data, true, null); }
                }
            }
            return "URP post-processing volume created (bloom, color, vignette, ACES).";
        }
        catch (System.Exception e)
        {
            return "Post-processing failed softly: " + e.Message;
        }
    }

    static Object GetOrAddEffect(System.Reflection.Assembly urpAsm, Object profile, System.Type profileType,
        System.Reflection.MethodInfo addMethod, string shortName)
    {
        var t = urpAsm.GetType("UnityEngine.Rendering.Universal." + shortName);
        if (t == null || addMethod == null) return null;
        var hasMethod = profileType.GetMethods()
            .FirstOrDefault(m => m.Name == "TryGet" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);
        if (hasMethod != null)
        {
            var tryGet = hasMethod.MakeGenericMethod(t);
            object[] args = { null };
            object result = tryGet.Invoke(profile, args);
            bool found = result is bool && (bool)result;
            if (found && args[0] != null) return (Object)args[0];
        }
        var added = addMethod.MakeGenericMethod(t).Invoke(profile, new object[] { false });
        return (Object)added;
    }

    static void SetParam(object effect, string fieldName, float value)
    {
        var f = effect.GetType().GetField(fieldName);
        if (f == null) return;
        object param = f.GetValue(effect);
        if (param == null) return;
        var prop = param.GetType().GetProperty("value");
        if (prop != null) prop.SetValue(param, value, null);
        var ovr = param.GetType().GetProperty("overrideState");
        if (ovr != null) ovr.SetValue(param, true, null);
    }

    static void SetUrpEffect(System.Reflection.Assembly urpAsm, Object profile, System.Type profileType,
        System.Reflection.MethodInfo addMethod, string shortName, string[][] floatFields)
    {
        Object effect = GetOrAddEffect(urpAsm, profile, profileType, addMethod, shortName);
        if (effect == null) return;
        foreach (var pair in floatFields)
        {
            float v;
            if (float.TryParse(pair[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out v))
                SetParam(effect, pair[0], v);
        }
        EditorUtility.SetDirty(effect);
    }

    static void SetUrpEffectEnum(System.Reflection.Assembly urpAsm, Object profile, System.Type profileType,
        System.Reflection.MethodInfo addMethod, string shortName, string fieldName, string enumValue)
    {
        Object effect = GetOrAddEffect(urpAsm, profile, profileType, addMethod, shortName);
        if (effect == null) return;
        var f = effect.GetType().GetField(fieldName);
        if (f == null) return;
        object param = f.GetValue(effect);
        if (param == null) return;
        var prop = param.GetType().GetProperty("value");
        if (prop != null && prop.PropertyType.IsEnum)
        {
            object val = System.Enum.Parse(prop.PropertyType, enumValue);
            prop.SetValue(param, val, null);
        }
        var ovr = param.GetType().GetProperty("overrideState");
        if (ovr != null) ovr.SetValue(param, true, null);
        EditorUtility.SetDirty(effect);
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(MAT_ROOT)) AssetDatabase.CreateFolder("Assets", "CityBuilder");
        if (!AssetDatabase.IsValidFolder(MAT_DIR)) AssetDatabase.CreateFolder(MAT_ROOT, "Generated");
    }
}

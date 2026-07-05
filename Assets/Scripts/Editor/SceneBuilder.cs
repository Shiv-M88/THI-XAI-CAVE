using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using XaiCave.Core;
using XaiCave.EHMI;
using XaiCave.Logging;
using XaiCave.Pedestrian;
using XaiCave.Vehicle;

namespace XaiCave.Editor
{
    // Builds the whole scene from code: URP settings, materials, the config assets,
    // and Main.unity with everything wired up. Run it from the "XAI CAVE > Rebuild
    // All" menu. Building the scene in code means rebuilding always gives the same
    // result - but it also means editing the scene by hand won't stick.
    public static class SceneBuilder
    {
        // ---- world layout (meters). Road runs along +X, crossing at origin. ----
        private const float RoadHalfWidth = 3.5f;      // must match ScenarioConfig default
        private const float SidewalkWidth = 4.5f;
        private const float RoadLength = 200f;
        private const float CrossingWidth = 4f;        // extent along the road axis
        private const float StopLineX = -5f;
        private const float LaneCenterZ = -1.75f;      // right-hand traffic, near lane

        private const string ScenePath = "Assets/Scenes/Main.unity";

        // ---- vehicle model ----
        // The car model's local transform. These match a transform that looked
        // right in the Inspector; change them here (not in the scene) if needed.
        private const string CarModelPath = "Assets/Models/Cybertruck.fbx";
        private static readonly Vector3 CarModelLocalPosition = new Vector3(0f, 0f, 0f);
        private static readonly Vector3 CarModelLocalEuler = new Vector3(-90f, -90f, 90f);
        private static readonly Vector3 CarModelLocalScale = new Vector3(100f, 100f, 100f);

        [MenuItem("XAI CAVE/Rebuild All (URP + Scene + Configs)")]
        public static void BuildAll()
        {
            SetupPlayerSettings();
            SetupRenderPipeline();
            CreateMaterials();
            CreateScenarioConfigs();
            BuildScene();

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            VerifySceneWiring();
            Debug.Log("SceneBuilder: rebuild complete.");
        }

        // ------------------------------------------------------------------ //

        private static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "THI";
            PlayerSettings.productName = "XAI CAVE - Explainable AV Test Scenario";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
        }

        private static void SetupRenderPipeline()
        {
            Directory.CreateDirectory("Assets/Settings");

            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, "Assets/Settings/URP_Renderer.asset");
            ResourceReloader.ReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);

            var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, "Assets/Settings/URP_Pipeline.asset");

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }

        // ------------------------------------------------------------------ //

        private struct Materials
        {
            public Material Ground, Asphalt, Sidewalk, StopLine, Zebra;
            public Material CarBody, CarGlass, Wheel, Pedestrian;
            public Material LightBand, Ring, WarnBeacon, GaugeFill;
        }

        private static Materials LoadMaterials()
        {
            return new Materials
            {
                Ground = LoadMat("Ground"),
                Asphalt = LoadMat("Asphalt"),
                Sidewalk = LoadMat("Sidewalk"),
                StopLine = LoadMat("StopLine"),
                Zebra = LoadMat("Zebra"),
                CarBody = LoadMat("CarBody"),
                CarGlass = LoadMat("CarGlass"),
                Wheel = LoadMat("Wheel"),
                Pedestrian = LoadMat("Pedestrian"),
                LightBand = LoadMat("LightBand"),
                Ring = LoadMat("PerceptionRing"),
                WarnBeacon = LoadMat("WarnBeacon"),
                GaugeFill = LoadMat("GaugeFill")
            };
        }

        private static Material LoadMat(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");

        // Makes the material assets; BuildScene loads them back by path.
        private static void CreateMaterials()
        {
            Lit("Ground", new Color(0.35f, 0.42f, 0.33f));
            Lit("Asphalt", new Color(0.22f, 0.22f, 0.24f));
            Lit("Sidewalk", new Color(0.5f, 0.5f, 0.5f));
            Lit("StopLine", new Color(0.85f, 0.85f, 0.85f));
            ZebraMaterial();
            Lit("CarBody", new Color(0.25f, 0.35f, 0.55f));
            Lit("CarGlass", new Color(0.1f, 0.12f, 0.15f));
            Lit("Wheel", new Color(0.08f, 0.08f, 0.08f));
            Lit("Pedestrian", new Color(0.75f, 0.45f, 0.2f));
            Unlit("LightBand", new Color(0f, 0.9f, 1f), transparent: false);
            Unlit("PerceptionRing", new Color(0f, 0.9f, 1f, 0.8f), transparent: true);
            Unlit("WarnBeacon", new Color(1f, 0.55f, 0f), transparent: false);
            Unlit("GaugeFill", new Color(0f, 0.9f, 1f), transparent: false);
        }

        private static Material Lit(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, $"Assets/Materials/{name}.mat");
            return material;
        }

        private static Material Unlit(string name, Color color, bool transparent)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            if (transparent)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(material, $"Assets/Materials/{name}.mat");
            return material;
        }

        // Zebra stripe texture, drawn in code.
        private static Material ZebraMaterial()
        {
            const string texturePath = "Assets/Materials/ZebraStripes.png";
            const int height = 256;
            const int stripePeriod = 32; // 8 stripes across the road

            var texture = new Texture2D(4, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                bool white = (y / stripePeriod) % 2 == 0;
                Color color = white ? new Color(0.85f, 0.85f, 0.85f) : new Color(0.22f, 0.22f, 0.24f);
                for (int x = 0; x < 4; x++) texture.SetPixel(x, y, color);
            }
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.1f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            AssetDatabase.CreateAsset(material, "Assets/Materials/Zebra.mat");
            return material;
        }

        // ------------------------------------------------------------------ //

        private static void CreateScenarioConfigs()
        {
            // All four assets are the same except for condition and perspective.
            CreateScenarioConfig("Baseline", ConditionType.Baseline, CameraPerspective.FirstPerson);
            CreateScenarioConfig("XAI", ConditionType.XAI, CameraPerspective.FirstPerson);
            CreateScenarioConfig("Baseline_ThirdPerson", ConditionType.Baseline, CameraPerspective.ThirdPerson);
            CreateScenarioConfig("XAI_ThirdPerson", ConditionType.XAI, CameraPerspective.ThirdPerson);
        }

        private static void CreateScenarioConfig(string assetName, ConditionType condition, CameraPerspective perspective)
        {
            var config = ScriptableObject.CreateInstance<ScenarioConfig>();
            config.condition = condition;
            config.perspective = perspective;
            AssetDatabase.CreateAsset(config, $"Assets/Data/{assetName}.asset");
        }

        // ------------------------------------------------------------------ //

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load assets after the new scene is open, or the references don't stick.
            var mat = LoadMaterials();
            var baselineConfig = AssetDatabase.LoadAssetAtPath<ScenarioConfig>("Assets/Data/Baseline.asset");
            var xaiConfig = AssetDatabase.LoadAssetAtPath<ScenarioConfig>("Assets/Data/XAI.asset");
            var baselineThirdPersonConfig = AssetDatabase.LoadAssetAtPath<ScenarioConfig>("Assets/Data/Baseline_ThirdPerson.asset");
            var xaiThirdPersonConfig = AssetDatabase.LoadAssetAtPath<ScenarioConfig>("Assets/Data/XAI_ThirdPerson.asset");

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.47f);

            // --- light ---
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            // --- environment ---
            var environment = new GameObject("Environment").transform;
            Flat("Ground", environment, new Vector3(0f, -0.02f, 0f), new Vector3(RoadLength + 40f, 120f, 1f), mat.Ground);
            Flat("Road", environment, Vector3.zero, new Vector3(RoadLength, RoadHalfWidth * 2f, 1f), mat.Asphalt);
            Flat("Sidewalk_South", environment, new Vector3(0f, 0.01f, -(RoadHalfWidth + SidewalkWidth / 2f)), new Vector3(RoadLength, SidewalkWidth, 1f), mat.Sidewalk);
            Flat("Sidewalk_North", environment, new Vector3(0f, 0.01f, RoadHalfWidth + SidewalkWidth / 2f), new Vector3(RoadLength, SidewalkWidth, 1f), mat.Sidewalk);
            Flat("ZebraCrossing", environment, new Vector3(0f, 0.02f, 0f), new Vector3(CrossingWidth, RoadHalfWidth * 2f, 1f), mat.Zebra);
            Flat("StopLineStripe", environment, new Vector3(StopLineX, 0.02f, LaneCenterZ), new Vector3(0.4f, RoadHalfWidth, 1f), mat.StopLine);

            var crossingCenter = new GameObject("CrossingCenter").transform;
            crossingCenter.SetParent(environment, false);
            crossingCenter.position = Vector3.zero; // local +Z = across the road

            var stopLineMarker = new GameObject("StopLineMarker").transform;
            stopLineMarker.SetParent(environment, false);
            stopLineMarker.position = new Vector3(StopLineX, 0f, LaneCenterZ);

            // --- vehicle path ---
            var path = new GameObject("VehiclePath").transform;
            var wp0 = new GameObject("WP_0").transform;
            wp0.SetParent(path, false);
            wp0.position = new Vector3(-RoadLength / 2f + 10f, 0f, LaneCenterZ);
            var wp1 = new GameObject("WP_1").transform;
            wp1.SetParent(path, false);
            wp1.position = new Vector3(RoadLength / 2f - 10f, 0f, LaneCenterZ);

            // --- vehicle ---
            var vehicleGo = new GameObject("AutomatedVehicle");
            vehicleGo.transform.position = new Vector3(-60f, 0f, LaneCenterZ);
            // Face the car down the road, the same way it will drive at play time.
            vehicleGo.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Bounds carBounds = AddCarVisual(vehicleGo.transform, mat);

            // Where to put the eHMI on the car, based on the model's real size
            // (+Z is the front). Pushed out a bit so the body doesn't hide them.
            float carFrontZ = carBounds.max.z;
            float carRoofY = carBounds.max.y;
            float carMidY = carBounds.center.y;
            float carLowY = carBounds.min.y;
            float carWidth = carBounds.size.x;

            var bandRenderer = Box("LightBand", vehicleGo.transform, new Vector3(0f, carMidY, carFrontZ + 0.05f), new Vector3(carWidth * 0.8f, 0.12f, 0.06f), mat.LightBand)
                .GetComponent<MeshRenderer>();
            bandRenderer.enabled = false;

            var detection = vehicleGo.AddComponent<DetectionSystem>();
            var vehicle = vehicleGo.AddComponent<VehicleController>();
            SetRefs(vehicle, ("stopLineMarker", stopLineMarker), ("detection", detection), ("crossingCenter", crossingCenter));
            SetArray(vehicle, "waypoints", new Object[] { wp0, wp1 });

            // --- pedestrian rig ---
            var rigGo = new GameObject("PedestrianRig");
            rigGo.transform.position = new Vector3(0f, 0f, -6.5f);
            var body = rigGo.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var capsule = rigGo.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.9f, 0f);
            capsule.radius = 0.3f;
            capsule.height = 1.8f;

            var eyeGo = new GameObject("Eye");
            eyeGo.transform.SetParent(rigGo.transform, false);
            eyeGo.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            eyeGo.tag = "MainCamera";
            var camera = eyeGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.72f, 0.88f);
            camera.nearClipPlane = 0.05f;
            eyeGo.AddComponent<AudioListener>();

            // Simple body (capsule + head + nose), only shown in third person.
            // No collider - we measure distance instead of colliding.
            var bodyGo = new GameObject("BodyVisual");
            bodyGo.transform.SetParent(rigGo.transform, false);
            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Torso";
            torso.transform.SetParent(bodyGo.transform, false);
            torso.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            torso.transform.localScale = new Vector3(0.55f, 0.7f, 0.55f);
            torso.GetComponent<MeshRenderer>().sharedMaterial = mat.Pedestrian;
            Object.DestroyImmediate(torso.GetComponent<Collider>());
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(bodyGo.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            head.transform.localScale = Vector3.one * 0.3f;
            head.GetComponent<MeshRenderer>().sharedMaterial = mat.Pedestrian;
            Object.DestroyImmediate(head.GetComponent<Collider>());
            Box("Nose", bodyGo.transform, new Vector3(0f, 1.55f, 0.17f), new Vector3(0.08f, 0.08f, 0.12f), mat.Pedestrian);
            bodyGo.SetActive(false); // enabled per trial by PedestrianRig.Configure

            rigGo.AddComponent<DesktopInputDriver>();
            var rig = rigGo.AddComponent<PedestrianRig>();
            SetRefs(rig, ("eye", eyeGo.transform), ("bodyVisual", bodyGo));

            // --- far-side trigger (ends the trial) ---
            // Placed a bit into the sidewalk so the pedestrian is fully off the road
            // before the trial ends.
            const float triggerMargin = 2.5f;
            var triggerGo = new GameObject("FarSideTrigger");
            triggerGo.transform.position = new Vector3(0f, 1f, RoadHalfWidth + triggerMargin + (SidewalkWidth - triggerMargin) / 2f);
            var triggerBox = triggerGo.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector3(16f, 2f, SidewalkWidth - triggerMargin);

            // --- eHMI (all modalities; active only in the XAI condition) ---
            var ehmiGo = new GameObject("EHMI");
            ehmiGo.transform.SetParent(vehicleGo.transform, false);

            var lightBand = ehmiGo.AddComponent<EhmiLightBand>();
            SetRefs(lightBand, ("bandRenderer", bandRenderer));

            // Bumper pictogram (the component builds its own figure/animation).
            var symbolGo = new GameObject("BumperSymbol");
            symbolGo.transform.SetParent(vehicleGo.transform, false);
            symbolGo.transform.localPosition = new Vector3(0f, carMidY, carFrontZ + 0.08f);
            symbolGo.transform.localScale = Vector3.one * 0.0016f;
            var symbolCanvas = symbolGo.AddComponent<Canvas>();
            symbolCanvas.renderMode = RenderMode.WorldSpace;
            symbolGo.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 380f);
            symbolGo.AddComponent<EhmiBumperSymbol>();

            ehmiGo.AddComponent<AudioSource>().spatialBlend = 0f; // mono; spatialized in the CAVE
            ehmiGo.AddComponent<EhmiAudioCue>();

            var ringGo = new GameObject("PerceptionRing");
            var ring = ringGo.AddComponent<EhmiPerceptionRing>();
            ringGo.GetComponent<MeshRenderer>().sharedMaterial = mat.Ring;
            ringGo.GetComponent<MeshRenderer>().enabled = false;
            SetRefs(ring, ("pedestrian", rig));

            // Revocation warning light: a flat amber strip low on the front bumper.
            float beaconY = carLowY + carBounds.size.y * 0.33f;
            var beaconRenderer = Box("WarnBeacon", vehicleGo.transform, new Vector3(0f, beaconY, carFrontZ + 0.04f), new Vector3(carWidth * 0.5f, 0.16f, 0.06f), mat.WarnBeacon)
                .GetComponent<MeshRenderer>();
            beaconRenderer.enabled = false;
            var warnGo = new GameObject("RevocationWarning");
            warnGo.transform.SetParent(vehicleGo.transform, false);
            warnGo.AddComponent<AudioSource>().spatialBlend = 0f; // mono; spatialized in the CAVE
            var revocationWarning = warnGo.AddComponent<EhmiRevocationWarning>();
            SetRefs(revocationWarning, ("beaconRenderer", beaconRenderer));

            // Speed gauge bar on the front bumper.
            var gaugeFillGo = Box("SpeedGaugeFill", vehicleGo.transform, new Vector3(0f, carLowY + 0.25f, carFrontZ + 0.06f), new Vector3(1.6f, 0.12f, 0.05f), mat.GaugeFill);
            var gaugeRenderer = gaugeFillGo.GetComponent<MeshRenderer>();
            gaugeRenderer.enabled = false;
            var speedGauge = ehmiGo.AddComponent<EhmiSpeedGauge>();
            SetRefs(speedGauge, ("gaugeFill", gaugeFillGo.transform), ("gaugeRenderer", gaugeRenderer));

            // --- HUD (screen space): condition label + trust probe ---
            var hudGo = new GameObject("HUD");
            var hudCanvas = hudGo.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudGo.AddComponent<CanvasScaler>();

            var conditionLabel = MakeText(hudGo.transform, "ConditionLabel", "", 30, TextAnchor.UpperLeft, Color.white);
            var labelRect = conditionLabel.rectTransform;
            labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(0f, 1f);
            labelRect.anchoredPosition = new Vector2(18f, -16f);
            labelRect.sizeDelta = new Vector2(1000f, 120f);

            var trustPanelGo = new GameObject("TrustPanel");
            trustPanelGo.transform.SetParent(hudGo.transform, false);
            var trustBg = trustPanelGo.AddComponent<Image>();
            trustBg.color = new Color(0f, 0f, 0f, 0.7f);
            Stretch(trustPanelGo.GetComponent<RectTransform>());
            var trustText = MakeText(trustPanelGo.transform, "Prompt", "", 30, TextAnchor.MiddleCenter, Color.white);
            Stretch(trustText.rectTransform);

            // --- experiment control ---
            var controlGo = new GameObject("ExperimentControl");
            var trustProbe = controlGo.AddComponent<TrustProbe>();
            SetRefs(trustProbe, ("panel", trustPanelGo), ("promptText", trustText));

            var trialManager = controlGo.AddComponent<TrialManager>();
            SetRefs(trialManager,
                ("baselineConfig", baselineConfig), ("xaiConfig", xaiConfig),
                ("baselineThirdPersonConfig", baselineThirdPersonConfig), ("xaiThirdPersonConfig", xaiThirdPersonConfig),
                ("vehicle", vehicle), ("detection", detection), ("pedestrian", rig),
                ("crossingCenter", crossingCenter), ("trustProbe", trustProbe),
                ("conditionLabel", conditionLabel));

            var logger = controlGo.AddComponent<TrialLogger>();
            SetRefs(logger, ("pedestrian", rig), ("vehicle", vehicle), ("crossingCenter", crossingCenter));

            var farSide = triggerGo.AddComponent<FarSideTrigger>();
            SetRefs(farSide, ("trialManager", trialManager));

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // Logs an error if any important reference didn't get wired up.
        private static void VerifySceneWiring()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var trialManager = Object.FindAnyObjectByType<TrialManager>();
            var serialized = new SerializedObject(trialManager);
            foreach (string field in new[] { "baselineConfig", "xaiConfig", "baselineThirdPersonConfig", "xaiThirdPersonConfig", "vehicle", "detection", "pedestrian", "crossingCenter", "trustProbe", "conditionLabel" })
            {
                if (serialized.FindProperty(field).objectReferenceValue == null)
                {
                    Debug.LogError($"SceneBuilder: TrialManager.{field} is null after scene save!");
                }
            }
        }

        // ---- helpers -------------------------------------------------------

        // A flat quad lying on the ground. Scale = (length X, width Z).
        private static GameObject Flat(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Wheel(Transform parent, Vector3 localPosition, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Wheel";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            go.transform.localScale = new Vector3(0.6f, 0.12f, 0.6f);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        // Adds the car: the imported model if it's there, otherwise the simple box
        // car. Uses the transform constants at the top. Returns the car's size so
        // the eHMI can be placed on the real bumper/roof.
        private static Bounds AddCarVisual(Transform parent, Materials mat)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CarModelPath);
            if (model == null)
            {
                Debug.LogWarning($"SceneBuilder: '{CarModelPath}' not found/imported yet — using the greybox car. " +
                                 "Let Unity import the model, then re-run XAI CAVE > Rebuild All.");
                BuildGreyboxCar(parent, mat);
                return new Bounds(new Vector3(0f, 0.75f, 0f), new Vector3(1.8f, 1.5f, 4.4f));
            }

            // Plain copy (Instantiate, not a prefab link) so it's easy to work with.
            var car = (GameObject)Object.Instantiate(model, parent);
            car.name = "CarModel";
            car.transform.localPosition = CarModelLocalPosition;
            car.transform.localEulerAngles = CarModelLocalEuler;
            car.transform.localScale = CarModelLocalScale;

            return LocalRendererBounds(parent, car);
        }

        // Size of all the renderers in a hierarchy, in the given frame's local space.
        private static Bounds LocalRendererBounds(Transform frame, GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            bool has = false;
            Bounds local = default;
            foreach (var r in renderers)
            {
                Vector3 c = r.bounds.center, e = r.bounds.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 world = c + new Vector3(
                        (i & 1) == 0 ? -e.x : e.x,
                        (i & 2) == 0 ? -e.y : e.y,
                        (i & 4) == 0 ? -e.z : e.z);
                    Vector3 lp = frame.InverseTransformPoint(world);
                    if (!has) { local = new Bounds(lp, Vector3.zero); has = true; }
                    else local.Encapsulate(lp);
                }
            }
            return has ? local : new Bounds(new Vector3(0f, 0.75f, 0f), new Vector3(1.8f, 1.5f, 4.4f));
        }

        // Simple box car, used if the model can't be loaded.
        private static void BuildGreyboxCar(Transform parent, Materials mat)
        {
            Box("Body", parent, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 0.7f, 4.4f), mat.CarBody);
            Box("Cabin", parent, new Vector3(0f, 1.15f, -0.3f), new Vector3(1.6f, 0.55f, 2f), mat.CarGlass);
            Wheel(parent, new Vector3(0.85f, 0.3f, 1.4f), mat.Wheel);
            Wheel(parent, new Vector3(-0.85f, 0.3f, 1.4f), mat.Wheel);
            Wheel(parent, new Vector3(0.85f, 0.3f, -1.4f), mat.Wheel);
            Wheel(parent, new Vector3(-0.85f, 0.3f, -1.4f), mat.Wheel);
        }

        private static Text MakeText(Transform parent, string name, string content, int fontSize, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // Sets private [SerializeField] references, like dragging them in the Inspector.
        private static void SetRefs(Component target, params (string field, Object value)[] assignments)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in assignments)
            {
                var property = serialized.FindProperty(field);
                if (property == null)
                {
                    Debug.LogError($"SceneBuilder: no serialized field '{field}' on {target.GetType().Name}");
                    continue;
                }
                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Component target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

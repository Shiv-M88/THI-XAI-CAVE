using UnityEngine;
using UnityEngine.UI;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // A little animated picture on the front bumper (instead of text, so it works
    // in any language). Built from simple UI shapes:
    //   detected / yielding -> a standing person ("I see you, I'm stopping")
    //   stopped             -> a walking person ("go ahead and cross")
    //   nudging (revocation) -> a moving car ("I'm going now")
    public sealed class EhmiBumperSymbol : EhmiComponent
    {
        [SerializeField] private Color figureColor = Color.white;
        [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.65f);

        [SerializeField, Tooltip("Leg/arm swing amplitude in degrees while the walking figure animates.")]
        private float swingAmplitude = 28f;

        [SerializeField, Tooltip("Walking-cycle frequency in Hz.")]
        private float walkFrequency = 1.6f;

        [SerializeField, Tooltip("Wheel spin speed in degrees/second while the car figure animates.")]
        private float wheelSpinSpeed = 260f;

        private RectTransform legLeft, legRight, armLeft, armRight, humanRoot;
        private RectTransform wheelLeft, wheelRight, carRoot;
        private GameObject humanFigure, carFigure;
        private static Sprite circleSprite;

        private enum SymbolMode { None, Standing, Walking, CarMoving }
        private SymbolMode currentMode = SymbolMode.None;

        private void Awake()
        {
            var panel = MakeImage(transform, "Panel", panelColor);
            Stretch(panel.rectTransform);
            BuildHumanFigure();
            BuildCarFigure();
        }

        protected override void ResetVisuals() => Apply(SymbolMode.None);

        protected override void OnVehicleStateChanged(VehicleState previous, VehicleState next) => Apply(ModeFor(next));

        private SymbolMode ModeFor(VehicleState state)
        {
            if (!Active) return SymbolMode.None;
            return state switch
            {
                VehicleState.PedestrianDetected => SymbolMode.Standing,
                VehicleState.Yielding => SymbolMode.Standing,
                VehicleState.Nudging => SymbolMode.CarMoving,
                VehicleState.Stopped => SymbolMode.Walking,
                _ => SymbolMode.None
            };
        }

        private void Apply(SymbolMode mode)
        {
            currentMode = mode;
            if (humanFigure != null) humanFigure.SetActive(mode == SymbolMode.Standing || mode == SymbolMode.Walking);
            if (carFigure != null) carFigure.SetActive(mode == SymbolMode.CarMoving);
            if (mode != SymbolMode.Walking) SetSwing(0f); // straighten limbs when standing
        }

        private void Update()
        {
            // Re-evaluate in case Active flipped after the last state event.
            SymbolMode mode = ModeFor(VehicleState);
            if (mode != currentMode) Apply(mode);

            if (currentMode == SymbolMode.Walking)
            {
                SetSwing(swingAmplitude * Mathf.Sin(2f * Mathf.PI * walkFrequency * Time.time));
            }
            else if (currentMode == SymbolMode.CarMoving)
            {
                float delta = wheelSpinSpeed * Time.deltaTime; // wheels roll forward
                wheelLeft.localRotation *= Quaternion.Euler(0f, 0f, -delta);
                wheelRight.localRotation *= Quaternion.Euler(0f, 0f, -delta);
                // Subtle bob so the whole car reads as "in motion".
                carRoot.anchoredPosition = new Vector2(0f, 2.5f * Mathf.Sin(2f * Mathf.PI * 2f * Time.time));
            }
        }

        // Legs swing opposite each other, arms opposite the legs.
        private void SetSwing(float degrees)
        {
            if (legLeft == null) return;
            legLeft.localRotation = Quaternion.Euler(0f, 0f, degrees);
            legRight.localRotation = Quaternion.Euler(0f, 0f, -degrees);
            armLeft.localRotation = Quaternion.Euler(0f, 0f, -degrees);
            armRight.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        // ---- procedural greybox figures (no character assets) ---------------

        private void BuildHumanFigure()
        {
            humanFigure = new GameObject("HumanFigure", typeof(RectTransform));
            humanFigure.transform.SetParent(transform, false);
            humanRoot = (RectTransform)humanFigure.transform;
            CenterRoot(humanRoot);

            // Limbs first so the torso/head paint over the joints.
            armLeft = Limb(humanRoot, "ArmLeft", new Vector2(-32f, 78f), new Vector2(18f, 80f));
            armRight = Limb(humanRoot, "ArmRight", new Vector2(32f, 78f), new Vector2(18f, 80f));
            legLeft = Limb(humanRoot, "LegLeft", new Vector2(-15f, -18f), new Vector2(22f, 96f));
            legRight = Limb(humanRoot, "LegRight", new Vector2(15f, -18f), new Vector2(22f, 96f));

            var torso = MakeImage(humanRoot, "Torso", figureColor);
            Center(torso.rectTransform, new Vector2(0f, 34f), new Vector2(40f, 118f));

            var head = MakeImage(humanRoot, "Head", figureColor);
            head.sprite = CircleSprite();
            Center(head.rectTransform, new Vector2(0f, 128f), new Vector2(70f, 70f));

            humanFigure.SetActive(false);
        }

        private void BuildCarFigure()
        {
            carFigure = new GameObject("CarFigure", typeof(RectTransform));
            carFigure.transform.SetParent(transform, false);
            carRoot = (RectTransform)carFigure.transform;
            CenterRoot(carRoot);

            var body = MakeImage(carRoot, "Body", figureColor);
            Center(body.rectTransform, new Vector2(0f, -6f), new Vector2(210f, 66f));

            var cabin = MakeImage(carRoot, "Cabin", figureColor);
            Center(cabin.rectTransform, new Vector2(6f, 40f), new Vector2(120f, 52f));

            wheelLeft = Wheel(carRoot, "WheelLeft", new Vector2(-62f, -48f));
            wheelRight = Wheel(carRoot, "WheelRight", new Vector2(62f, -48f));

            carFigure.SetActive(false);
        }

        // A wheel with a spoke so you can see it spinning.
        private RectTransform Wheel(RectTransform parent, string name, Vector2 pos)
        {
            var wheel = MakeImage(parent, name, figureColor);
            wheel.sprite = CircleSprite();
            var rt = wheel.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(56f, 56f);

            var spoke = MakeImage(rt, "Spoke", panelColor);
            var srt = spoke.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = Vector2.zero;
            srt.sizeDelta = new Vector2(12f, 44f);
            return rt;
        }

        // A limb pivoted at its top so it swings from the joint.
        private RectTransform Limb(RectTransform parent, string name, Vector2 jointPos, Vector2 size)
        {
            var img = MakeImage(parent, name, figureColor);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 1f);       // top edge = the joint
            rt.anchoredPosition = jointPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static void CenterRoot(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        private static void Center(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // A white circle sprite (for the head and wheels), made once.
        private static Sprite CircleSprite()
        {
            if (circleSprite != null) return circleSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 c = new(size / 2f, size / 2f);
            float r = size / 2f - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = (new Vector2(x + 0.5f, y + 0.5f) - c).magnitude <= r;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return circleSprite;
        }
    }
}

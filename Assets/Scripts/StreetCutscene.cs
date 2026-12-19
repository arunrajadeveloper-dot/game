using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Plays the South Tamil Nadu street cutscene on the open scene.
/// Press R while playing to start it again.
/// </summary>
[DefaultExecutionOrder(-20)]
public partial class StreetCutscene : MonoBehaviour
{
    const float TruckHeight = 4.45f;
    const float WomanHeight = 3.05f;
    const float PotHeight = 0.92f;
    const float CanHeight = 1.12f;

    static readonly Vector2 WaitingSpot = new Vector2(0.48f, 0.34f);
    static readonly Vector2 ParkedSpot = new Vector2(0.62f, 0.27f);

    // Women stand just in front of the parked tanker. Pots sit on the road closer to it.
    static readonly Vector2[] LineA =
    {
        new Vector2(0.50f, 0.155f),
        new Vector2(0.56f, 0.145f),
        new Vector2(0.62f, 0.150f),
        new Vector2(0.68f, 0.140f),
    };

    static readonly Vector2[] LineB =
    {
        new Vector2(0.53f, 0.195f),
        new Vector2(0.59f, 0.185f),
        new Vector2(0.65f, 0.190f),
        new Vector2(0.71f, 0.175f),
    };

    static readonly Vector2[] PotTargets =
    {
        new Vector2(0.50f, 0.215f),
        new Vector2(0.55f, 0.210f),
        new Vector2(0.60f, 0.208f),
        new Vector2(0.65f, 0.204f),
        new Vector2(0.53f, 0.248f),
        new Vector2(0.58f, 0.244f),
        new Vector2(0.63f, 0.240f),
        new Vector2(0.68f, 0.236f),
    };

    static readonly Vector2[] DoorsA =
    {
        new Vector2(0.07f, 0.44f),
        new Vector2(0.13f, 0.50f),
        new Vector2(0.05f, 0.36f),
        new Vector2(0.17f, 0.46f),
    };

    static readonly Vector2[] DoorsB =
    {
        new Vector2(0.10f, 0.48f),
        new Vector2(0.16f, 0.40f),
        new Vector2(0.08f, 0.34f),
        new Vector2(0.19f, 0.43f),
    };

    class Woman
    {
        public Transform root;
        public SpriteRenderer body;
        public SpriteRenderer shadow;
        public Sprite[] walk;
        public Sprite stand;
        public GameObject pot;
        public SpriteRenderer potRenderer;
        public SpriteRenderer fill;
        public Vector2 pos;
        public Vector2 potPos;
        public int line;
        public float phase;
        public float fillAmount;
        public float potWorldHeight;
        public bool faceRight = true;
        public bool walking;
        public bool busy;
        public bool arrived;
        public bool filling;
        public bool potPlaced;
        public Vector2 potTarget;
        public bool alive = true;
        public bool selectable;
        public bool isPlayer;
        public bool ko;
        public int hp = 100;
        public float actionTimer;
        public float attackCooldown;
        public float flash;
        public string action = "";
        public SpriteRenderer arrow;
        public SpriteRenderer hpBack;
        public SpriteRenderer hpFill;
    }

    class Hose
    {
        public float valveU;
        public float valveV;
        public Vector2 end;
        public float drop;
        public readonly List<SpriteRenderer> segments = new List<SpriteRenderer>();
        public readonly List<SpriteRenderer> stream = new List<SpriteRenderer>();
    }

    class Puff
    {
        public SpriteRenderer renderer;
        public float life;
        public float age;
        public float strength = 0.35f;
        public float grow;
        public Vector3 velocity;
    }

    readonly List<Woman> women = new List<Woman>();
    readonly List<Woman>[] queues = { new List<Woman>(), new List<Woman>() };
    readonly List<Puff> puffs = new List<Puff>();
    readonly Hose[] hoses = { new Hose(), new Hose() };

    Camera cam;
    Transform worldRoot;
    SpriteRenderer truck;
    SpriteRenderer truckShadow;
    Material unlit;
    Sprite blob;
    Sprite capsule;
    Sprite column;
    Sprite rearSprite;

    Vector2 truckPos;
    float truckSquash = 1f;
    bool truckOn;

    Vector2 camLook;
    Vector2 camLookTarget;
    float camView;
    float camViewTarget;
    float streetWidth;
    float streetHeight;

    Text titleText;
    Text detailText;
    Canvas hudCanvas;
    int linesFinished;
    bool announcedFill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindAnyObjectByType<StreetCutscene>() != null)
            return;
        new GameObject("Street Cutscene").AddComponent<StreetCutscene>();
    }

    void Awake()
    {
        cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
        }

        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.42f, 0.36f, 0.30f);
        cam.transform.position = new Vector3(0f, 0f, -10f);

        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        unlit = new Material(shader);

        blob = MakeBlobSprite(48);
        capsule = MakeCapsuleSprite();
        column = MakeColumnSprite();

        worldRoot = new GameObject("Street Actors").transform;
        BuildHud();

        if (!BuildStreet())
            return;

        camView = camViewTarget = FullViewHeight();
        camLook = camLookTarget = new Vector2(0.50f, 0.46f);
        ApplyCamera();
    }

    void Start()
    {
        if (streetWidth <= 0f)
            return;
        StartCoroutine(Play());
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame && streetWidth > 0f)
        {
            Replay();
            return;
        }

        if (phase == PlayPhase.Choose)
            UpdateChoice(keyboard);
        else if (phase == PlayPhase.Fight)
            UpdateFight(keyboard);
        else if (phase == PlayPhase.Victory)
            AnimateVictoryStars();
    }

    void LateUpdate()
    {
        if (streetWidth <= 0f)
            return;

        float blend = 1f - Mathf.Exp(-2.4f * Time.deltaTime);
        camLook = Vector2.Lerp(camLook, camLookTarget, blend);
        camView = Mathf.Lerp(camView, camViewTarget, blend);
        ApplyCamera();

        if (truckOn)
            PlaceTruck();

        for (int i = 0; i < women.Count; i++)
        {
            if (women[i].alive)
            {
                ApplyWoman(women[i]);
                SyncPot(women[i]);
            }
        }

        PlaceFightMarkers();
        UpdateHoses();
        UpdatePuffs();
    }

    void Replay()
    {
        StopAllCoroutines();
        ClearActors();
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        phase = PlayPhase.Cutscene;
        HideVictory();
        camLookTarget = new Vector2(0.50f, 0.42f);
        camViewTarget = FullViewHeight();
        SetCaption("South Tamil Nadu", "The street is quiet. The tea shop is open on the right.");
        yield return new WaitForSeconds(0.8f);

        CreateTruck(SpriteOf("truck_drive"), WaitingSpot);
        SetCaption("The tanker is waiting", "It sits in the middle of the road.");
        camLookTarget = new Vector2(0.50f, 0.36f);
        camViewTarget = FullViewHeight() * 0.74f;
        yield return FadeTruck(1f, 0.7f);
        yield return new WaitForSeconds(2.1f);

        SetCaption("The tanker parks", "It pulls over to the tea-shop curb.");
        camLookTarget = new Vector2(0.58f, 0.30f);
        camViewTarget = FullViewHeight() * 0.64f;
        yield return Drive(WaitingSpot, ParkedSpot, 3.6f, SpriteOf("truck_drive"));
        yield return Halt();

        SetCaption("The women come out", "They bring their kodams and water cans to the tanker.");
        camLookTarget = new Vector2(0.58f, 0.24f);
        camViewTarget = FullViewHeight() * 0.54f;
        BuildCrowd();
        StartCoroutine(PutEveryPotDown());
        yield return SendCrowd();

        while (!AllPotsPlaced())
            yield return null;

        SetCaption("The pots are on the ground", "Choose who you will fight as.");
        yield return new WaitForSeconds(0.6f);
        BeginChoice();
        while (phase == PlayPhase.Choose || phase == PlayPhase.Fight)
            yield return null;
    }

    IEnumerator FadeTruck(float targetAlpha, float seconds)
    {
        float start = truck.color.a;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            Color color = truck.color;
            color.a = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(t));
            truck.color = color;
            Color shadow = truckShadow.color;
            shadow.a = 0.32f * color.a;
            truckShadow.color = shadow;
            yield return null;
        }
    }

    IEnumerator PutEveryPotDown()
    {
        while (!EveryoneArrived())
            yield return null;

        SetCaption("They set the pots down", "Every container goes on the ground beside the tanker.");
        for (int i = 0; i < women.Count; i++)
        {
            StartCoroutine(PlacePot(women[i]));
            yield return new WaitForSeconds(0.07f);
        }
    }

    bool EveryoneArrived()
    {
        if (women.Count == 0)
            return false;
        for (int i = 0; i < women.Count; i++)
        {
            if (!women[i].arrived)
                return false;
        }
        return true;
    }

    bool AllPotsPlaced()
    {
        if (women.Count == 0)
            return false;
        for (int i = 0; i < women.Count; i++)
        {
            if (!women[i].potPlaced)
                return false;
        }
        return true;
    }

    IEnumerator Drive(Vector2 from, Vector2 to, float seconds, Sprite sprite)
    {
        truck.sprite = sprite;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            truckPos = Vector2.Lerp(from, to, eased);
            if (Random.value < 0.45f)
                SpawnPuff(truckPos + new Vector2(Random.Range(-0.03f, 0.03f), 0.01f));
            yield return null;
        }
        truckPos = to;
    }

    IEnumerator Halt()
    {
        Vector2 parked = truckPos;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.55f;
            float shake = Mathf.Sin(t * 38f) * 0.006f * (1f - t);
            truckPos = parked + new Vector2(shake, 0f);
            yield return null;
        }
        truckPos = parked;
    }

    IEnumerator ShowRear()
    {
        truck.sprite = rearSprite;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.4f;
            truckSquash = Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        truckSquash = 1f;
    }

    IEnumerator DropHoses()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 1.25f;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            hoses[0].drop = eased;
            hoses[1].drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t - 0.08f));
            yield return null;
        }
        hoses[0].drop = 1f;
        hoses[1].drop = 1f;
    }

    IEnumerator SendCrowd()
    {
        for (int i = 0; i < 4; i++)
        {
            StartCoroutine(Rush(queues[0][i], DoorsA[i], LineA[i]));
            StartCoroutine(Rush(queues[1][i], DoorsB[i], LineB[i]));
            yield return new WaitForSeconds(0.26f);
        }
    }

    IEnumerator Rush(Woman woman, Vector2 door, Vector2 slot)
    {
        woman.pos = door;
        woman.arrived = false;
        woman.busy = true;
        Vector2 mid = new Vector2(
            Mathf.Lerp(door.x, slot.x, 0.42f),
            Mathf.Lerp(door.y, slot.y, 0.4f));
        yield return Move(woman, mid, 1.05f);
        yield return Move(woman, slot, 1.25f);
        woman.faceRight = woman.pos.x < truckPos.x;
        woman.arrived = true;
        woman.busy = false;
    }

    IEnumerator ServeLine(int line)
    {
        var queue = queues[line];
        var slots = line == 0 ? LineA : LineB;
        if (queue.Count == 0)
        {
            linesFinished++;
            yield break;
        }

        while (!queue[0].arrived)
            yield return null;

        while (queue.Count > 0)
        {
            Woman woman = queue[0];
            while (woman.busy)
                yield return null;

            woman.faceRight = line == 0;
            yield return PlacePot(woman);
            woman.filling = true;
            hoses[line].drop = 1f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 2.7f;
                woman.fillAmount = Mathf.Clamp01(t);
                yield return null;
            }
            woman.filling = false;
            woman.fillAmount = 1f;
            yield return new WaitForSeconds(0.25f);
            yield return LiftPot(woman);

            queue.RemoveAt(0);
            yield return Leave(woman);

            for (int i = 0; i < queue.Count; i++)
            {
                queue[i].busy = true;
                queue[i].arrived = false;
                StartCoroutine(StepForward(queue[i], slots[i], line));
            }

            if (queue.Count > 0)
            {
                while (queue[0].busy || !queue[0].arrived)
                    yield return null;
            }
        }

        linesFinished++;
    }

    IEnumerator StepForward(Woman woman, Vector2 slot, int line)
    {
        yield return Move(woman, slot, 0.7f);
        woman.faceRight = line == 0;
        woman.arrived = true;
    }

    IEnumerator PlacePot(Woman woman)
    {
        Vector2 hand = woman.pos + new Vector2(woman.faceRight ? 0.01f : -0.01f, 0.05f);
        Vector2 ground = woman.potTarget;
        woman.pot.SetActive(true);
        woman.potRenderer.color = Color.white;
        woman.fill.color = new Color(0.25f, 0.58f, 0.95f, 0.55f);
        woman.potPos = hand;
        woman.fillAmount = 0f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.45f;
            woman.potPos = Vector2.Lerp(hand, ground, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            yield return null;
        }
        woman.potPos = ground;
        woman.potPlaced = true;
    }

    IEnumerator LiftPot(Woman woman)
    {
        Vector2 from = woman.potPos;
        Vector2 to = woman.pos + new Vector2(0f, 0.06f);
        float t = 0f;
        Color color = woman.potRenderer.color;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.4f;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            woman.potPos = Vector2.Lerp(from, to, eased);
            color.a = 1f - eased;
            woman.potRenderer.color = color;
            woman.fill.color = new Color(0.25f, 0.58f, 0.95f, 0.55f * (1f - eased));
            yield return null;
        }
        woman.pot.SetActive(false);
        woman.potRenderer.color = Color.white;
        woman.fillAmount = 0f;
    }

    IEnumerator Leave(Woman woman)
    {
        Vector2 outFront = new Vector2(woman.pos.x, 0.055f);
        Vector2 outLeft = new Vector2(-0.06f, 0.07f);
        yield return Move(woman, outFront, 0.55f);
        yield return Move(woman, outLeft, 1.15f);
        woman.alive = false;
        woman.root.gameObject.SetActive(false);
    }

    IEnumerator Move(Woman woman, Vector2 target, float seconds)
    {
        Vector2 start = woman.pos;
        woman.busy = true;
        woman.arrived = false;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            woman.pos = Vector2.Lerp(start, target, eased);
            woman.walking = true;
            woman.faceRight = target.x >= start.x - 0.0001f;
            yield return null;
        }
        woman.pos = target;
        woman.walking = false;
        woman.busy = false;
    }

    bool BuildStreet()
    {
        Sprite background = SpriteOf("bg_street");
        rearSprite = SpriteOf("truck_rear");
        if (background == null || rearSprite == null || SpriteOf("truck_drive") == null)
        {
            Debug.LogError("Street cutscene sprites did not import. Check Assets/Resources/Cutscene.");
            return false;
        }

        streetWidth = background.rect.width / background.pixelsPerUnit;
        streetHeight = background.rect.height / background.pixelsPerUnit;

        var go = new GameObject("Street");
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = background;
        renderer.sharedMaterial = unlit;
        renderer.sortingOrder = -100;

        hoses[0].valveU = 0.55f;
        hoses[0].valveV = 0.43f;
        hoses[0].end = new Vector2(0.590f, 0.215f);
        hoses[1].valveU = 0.76f;
        hoses[1].valveV = 0.40f;
        hoses[1].end = new Vector2(0.650f, 0.185f);
        return true;
    }

    void EnsureHoses()
    {
        if (hoses[0].segments.Count > 0)
            return;
        for (int i = 0; i < hoses.Length; i++)
            BuildHose(hoses[i]);
    }

    void CreateTruck(Sprite sprite, Vector2 pos)
    {
        truckPos = pos;
        truckSquash = 1f;
        var go = new GameObject("Tanker");
        go.transform.SetParent(worldRoot, false);
        truck = go.AddComponent<SpriteRenderer>();
        truck.sprite = sprite;
        truck.sharedMaterial = unlit;
        truck.color = new Color(1f, 1f, 1f, 0f);

        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(go.transform, false);
        truckShadow = shadowGo.AddComponent<SpriteRenderer>();
        truckShadow.sprite = blob;
        truckShadow.sharedMaterial = unlit;
        truckShadow.color = new Color(0f, 0f, 0f, 0f);
        truckShadow.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        truckShadow.transform.localScale = new Vector3(4.2f, 0.7f, 1f);
        truckOn = true;
    }

    void BuildCrowd()
    {
        AddWoman(0, new[] { "woman_walk_blue_a", "woman_walk_blue_b", "woman_walk_blue_c" }, "woman_stand_blue", "pot_blue", PotHeight);
        AddWoman(0, new[] { "woman_walk_yellow" }, "woman_stand_yellow", "pot_yellow", PotHeight);
        AddWoman(0, new[] { "woman_walk_pink" }, "woman_stand_wave", "pot_pink", PotHeight);
        AddWoman(0, new[] { "woman_walk_blue_b", "woman_walk_blue_c", "woman_walk_blue_a" }, "woman_stand_two", "pot_orange", PotHeight);

        AddWoman(1, new[] { "woman_walk_blue_c", "woman_walk_blue_a", "woman_walk_blue_b" }, "woman_stand_pink_yellow", "can_blue", CanHeight);
        AddWoman(1, new[] { "woman_walk_yellow" }, "woman_stand_yellow", "can_light", CanHeight);
        AddWoman(1, new[] { "woman_walk_pink" }, "woman_stand_two", "pot_yellow", PotHeight);
        AddWoman(1, new[] { "woman_walk_blue_a", "woman_walk_blue_c" }, "woman_stand_blue", "pot_pink", PotHeight);
    }

    void AddWoman(int line, string[] walkNames, string standName, string potName, float potHeight)
    {
        Sprite stand = SpriteOf(standName);
        Sprite potSprite = SpriteOf(potName);
        var walk = new List<Sprite>();
        for (int i = 0; i < walkNames.Length; i++)
        {
            Sprite frame = SpriteOf(walkNames[i]);
            if (frame != null)
                walk.Add(frame);
        }
        if (stand == null || walk.Count == 0 || potSprite == null)
            return;

        var go = new GameObject(line == 0 ? "Woman Left" : "Woman Right");
        go.transform.SetParent(worldRoot, false);
        var body = go.AddComponent<SpriteRenderer>();
        body.sprite = walk[0];
        body.sharedMaterial = unlit;

        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(go.transform, false);
        var shadow = shadowGo.AddComponent<SpriteRenderer>();
        shadow.sprite = blob;
        shadow.sharedMaterial = unlit;
        shadow.color = new Color(0f, 0f, 0f, 0.30f);
        shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        shadow.transform.localScale = new Vector3(1.7f, 0.32f, 1f);

        var potGo = new GameObject("Container");
        potGo.transform.SetParent(worldRoot, false);
        var potRenderer = potGo.AddComponent<SpriteRenderer>();
        potRenderer.sprite = potSprite;
        potRenderer.sharedMaterial = unlit;
        potGo.SetActive(false);

        var fillGo = new GameObject("Water");
        fillGo.transform.SetParent(worldRoot, false);
        var fill = fillGo.AddComponent<SpriteRenderer>();
        fill.sprite = column;
        fill.sharedMaterial = unlit;
        fill.color = new Color(0.25f, 0.58f, 0.95f, 0.55f);
        fill.enabled = false;

        var woman = new Woman
        {
            root = go.transform,
            body = body,
            shadow = shadow,
            walk = walk.ToArray(),
            stand = stand,
            pot = potGo,
            potRenderer = potRenderer,
            fill = fill,
            line = line,
            phase = Random.Range(0f, 1f),
            potWorldHeight = potHeight,
            potTarget = PotTargets[Mathf.Min(women.Count, PotTargets.Length - 1)],
            pos = line == 0 ? DoorsA[queues[0].Count] : DoorsB[queues[1].Count],
        };
        women.Add(woman);
        queues[line].Add(woman);
        go.SetActive(false);
    }

    void BuildHose(Hose hose)
    {
        var root = new GameObject("Hose").transform;
        root.SetParent(worldRoot, false);
        for (int i = 0; i < 14; i++)
            hose.segments.Add(MakeBead(root, capsule, new Color(0.15f, 0.46f, 0.20f, 1f)));
        for (int i = 0; i < 10; i++)
            hose.stream.Add(MakeBead(root, blob, new Color(0.45f, 0.78f, 0.98f, 0.9f)));
    }

    SpriteRenderer MakeBead(Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject("Bead");
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = unlit;
        renderer.color = color;
        renderer.enabled = false;
        return renderer;
    }

    void PlaceTruck()
    {
        float depth = Depth(truckPos.y);
        truck.transform.position = ToWorld(truckPos);
        float spriteHeight = truck.sprite.bounds.size.y;
        float scale = TruckHeight * depth / Mathf.Max(0.01f, spriteHeight);
        truck.transform.localScale = new Vector3(scale * truckSquash, scale, 1f);
        int order = SortOrder(truckPos.y);
        truck.sortingOrder = order;
        truckShadow.sortingOrder = order - 1;
    }

    void ApplyWoman(Woman woman)
    {
        if (!woman.root.gameObject.activeSelf)
            woman.root.gameObject.SetActive(true);

        Sprite frame = FightFrame(woman);
        float bob = 0f;
        if (frame == null && woman.walking && woman.walk.Length > 0)
        {
            int index = Mathf.FloorToInt((Time.time + woman.phase) * 7.5f) % woman.walk.Length;
            frame = woman.walk[index];
            bob = Mathf.Abs(Mathf.Sin((Time.time + woman.phase) * 12f)) * 0.07f * Depth(woman.pos.y);
        }

        if (frame == null)
            frame = woman.stand;
        woman.body.sprite = frame;
        woman.body.flipX = !woman.faceRight;
        float depth = Depth(woman.pos.y);
        woman.root.position = ToWorld(woman.pos) + Vector3.up * bob;
        float spriteHeight = frame.bounds.size.y;
        if (woman.stand != null && frame != woman.stand && System.Array.IndexOf(woman.walk, frame) < 0)
            spriteHeight = woman.stand.bounds.size.y;
        float scale = WomanHeight * depth / Mathf.Max(0.01f, spriteHeight);
        woman.root.localScale = new Vector3(scale, scale, 1f);
        int order = SortOrder(woman.pos.y);
        woman.body.sortingOrder = order;
        woman.shadow.sortingOrder = order - 1;
    }

    void SyncPot(Woman woman)
    {
        if (!woman.pot.activeSelf)
        {
            woman.fill.enabled = false;
            return;
        }

        float depth = Depth(woman.potPos.y);
        woman.pot.transform.position = ToWorld(woman.potPos);
        float spriteHeight = woman.potRenderer.sprite.bounds.size.y;
        float scale = woman.potWorldHeight * depth / Mathf.Max(0.01f, spriteHeight);
        woman.pot.transform.localScale = new Vector3(scale, scale, 1f);
        int order = SortOrder(woman.potPos.y) + 4;
        woman.potRenderer.sortingOrder = order;

        if (woman.fillAmount > 0.02f)
        {
            woman.fill.enabled = true;
            Bounds potBounds = woman.potRenderer.bounds;
            float waterHeight = potBounds.size.y * Mathf.Lerp(0.08f, 0.60f, woman.fillAmount);
            float waterWidth = potBounds.size.x * 0.48f;
            woman.fill.transform.position = new Vector3(
                potBounds.center.x,
                potBounds.min.y + potBounds.size.y * 0.10f + waterHeight * 0.5f,
                0f);
            Vector3 fillSize = woman.fill.sprite.bounds.size;
            woman.fill.transform.localScale = new Vector3(
                waterWidth / Mathf.Max(0.001f, fillSize.x),
                waterHeight / Mathf.Max(0.001f, fillSize.y),
                1f);
            woman.fill.sortingOrder = order + 1;
        }
        else
        {
            woman.fill.enabled = false;
        }
    }

    void UpdateHoses()
    {
        bool rearShowing = truckOn && truck != null && truck.sprite == rearSprite;
        for (int i = 0; i < hoses.Length; i++)
        {
            Hose hose = hoses[i];
            if (!rearShowing || hose.drop <= 0.01f)
            {
                SetBeads(hose.segments, false);
                SetBeads(hose.stream, false);
                continue;
            }

            Vector3 valve = ValveWorld(hose.valveU, hose.valveV);
            Vector3 tip = Vector3.Lerp(valve, ToWorld(hose.end), hose.drop);
            float sag = 0.42f * hose.drop * Depth(truckPos.y);
            Vector3 mid = (valve + tip) * 0.5f + Vector3.down * sag;
            DrawRope(hose.segments, valve, mid, tip, 0.11f * Depth(truckPos.y), SortOrder(truckPos.y) + 30);

            Woman filler = Filler(i);
            if (filler != null && filler.filling && filler.pot.activeSelf)
            {
                Vector3 mouth = filler.potRenderer.bounds.center
                    + Vector3.up * filler.potRenderer.bounds.extents.y * 0.75f;
                DrawStream(hose.stream, tip, mouth);
            }
            else
            {
                SetBeads(hose.stream, false);
            }
        }
    }

    void DrawRope(List<SpriteRenderer> beads, Vector3 a, Vector3 b, Vector3 c, float thickness, int order)
    {
        int count = beads.Count;
        for (int i = 0; i < count; i++)
        {
            float t0 = i / (float)count;
            float t1 = (i + 1) / (float)count;
            Vector3 p0 = Bezier(a, b, c, t0);
            Vector3 p1 = Bezier(a, b, c, t1);
            Vector3 delta = p1 - p0;
            SpriteRenderer bead = beads[i];
            bead.enabled = delta.sqrMagnitude > 0.000001f;
            bead.transform.position = (p0 + p1) * 0.5f;
            bead.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            Vector3 size = bead.sprite.bounds.size;
            bead.transform.localScale = new Vector3(
                delta.magnitude / Mathf.Max(0.001f, size.x),
                thickness / Mathf.Max(0.001f, size.y),
                1f);
            bead.sortingOrder = order;
        }
    }

    void DrawStream(List<SpriteRenderer> beads, Vector3 from, Vector3 to)
    {
        float scroll = Time.time * 1.7f;
        for (int i = 0; i < beads.Count; i++)
        {
            float u = Mathf.Repeat(scroll + i / (float)beads.Count, 1f);
            Vector3 pos = Vector3.Lerp(from, to, u);
            pos.x += Mathf.Sin((Time.time + i) * 9f) * 0.02f;
            SpriteRenderer bead = beads[i];
            bead.enabled = true;
            bead.transform.position = pos;
            bead.transform.rotation = Quaternion.identity;
            float size = Mathf.Lerp(0.16f, 0.07f, u);
            Vector3 sprite = bead.sprite.bounds.size;
            bead.transform.localScale = new Vector3(size / sprite.x, size / sprite.y, 1f);
            Color color = bead.color;
            color.a = Mathf.Lerp(0.95f, 0.15f, u);
            bead.color = color;
            bead.sortingOrder = 1800;
        }
    }

    static void SetBeads(List<SpriteRenderer> beads, bool enabled)
    {
        for (int i = 0; i < beads.Count; i++)
            beads[i].enabled = enabled;
    }

    Woman Filler(int line)
    {
        var queue = queues[line];
        if (queue.Count == 0)
            return null;
        Woman woman = queue[0];
        return woman.filling ? woman : null;
    }

    bool SomeoneIsFilling()
    {
        for (int i = 0; i < women.Count; i++)
        {
            if (women[i].filling)
                return true;
        }
        return false;
    }

    Vector2 PotOnGround(Woman woman)
    {
        float side = woman.line == 0 ? 0.022f : -0.016f;
        return woman.pos + new Vector2(side, 0.012f);
    }

    Vector3 ValveWorld(float u, float v)
    {
        Bounds bounds = truck.sprite.bounds;
        Vector3 local = new Vector3(bounds.min.x + bounds.size.x * u, bounds.min.y + bounds.size.y * v, 0f);
        return truck.transform.TransformPoint(local);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    Vector3 ToWorld(Vector2 normalized)
    {
        return new Vector3((normalized.x - 0.5f) * streetWidth, (normalized.y - 0.5f) * streetHeight, 0f);
    }

    static float Depth(float normalizedY)
    {
        float t = Mathf.InverseLerp(0.58f, 0.12f, normalizedY);
        t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        return Mathf.Lerp(0.18f, 1f, t);
    }

    static int SortOrder(float normalizedY)
    {
        return 300 + Mathf.RoundToInt((0.65f - normalizedY) * 500f);
    }

    void SpawnPuff(Vector2 normalized)
    {
        if (puffs.Count > 20)
            return;
        var go = new GameObject("Dust");
        go.transform.SetParent(worldRoot, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = blob;
        renderer.sharedMaterial = unlit;
        renderer.color = new Color(0.55f, 0.45f, 0.32f, 0.35f);
        renderer.sortingOrder = SortOrder(normalized.y) - 2;
        go.transform.position = ToWorld(normalized);
        float scale = Random.Range(0.25f, 0.55f) * Depth(normalized.y);
        go.transform.localScale = new Vector3(scale, scale * 0.6f, 1f);
        puffs.Add(new Puff
        {
            renderer = renderer,
            life = Random.Range(0.35f, 0.6f),
            velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.05f, 0.25f), 0f),
        });
    }

    void UpdatePuffs()
    {
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            Puff puff = puffs[i];
            puff.age += Time.deltaTime;
            if (puff.renderer == null || puff.age >= puff.life)
            {
                if (puff.renderer != null)
                    Destroy(puff.renderer.gameObject);
                puffs.RemoveAt(i);
                continue;
            }
            puff.renderer.transform.position += puff.velocity * Time.deltaTime;
            if (puff.grow > 0f)
            {
                Vector3 size = puff.renderer.transform.localScale;
                float grow = puff.grow * Time.deltaTime;
                size.x += grow;
                size.y += grow * 0.7f;
                puff.renderer.transform.localScale = size;
            }
            Color color = puff.renderer.color;
            color.a = puff.strength * (1f - puff.age / puff.life);
            puff.renderer.color = color;
        }
    }

    void ApplyCamera()
    {
        float view = Mathf.Max(1f, camView);
        float halfH = view * 0.5f;
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        float halfW = halfH * aspect;
        float x = (camLook.x - 0.5f) * streetWidth;
        float y = (camLook.y - 0.5f) * streetHeight;
        float limitX = Mathf.Max(0f, streetWidth * 0.5f - halfW);
        float limitY = Mathf.Max(0f, streetHeight * 0.5f - halfH);
        cam.transform.position = new Vector3(Mathf.Clamp(x, -limitX, limitX), Mathf.Clamp(y, -limitY, limitY), -10f);
        cam.orthographicSize = halfH;
    }

    float FullViewHeight()
    {
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
        float streetAspect = streetWidth / Mathf.Max(0.01f, streetHeight);
        if (aspect >= streetAspect)
            return streetHeight;
        return streetWidth / aspect;
    }

    void BuildHud()
    {
        var canvasGo = new GameObject("Cutscene UI");
        hudCanvas = canvasGo.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var canvas = hudCanvas;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasGo.AddComponent<GraphicRaycaster>();

        var banner = new GameObject("Banner", typeof(RectTransform), typeof(Image));
        banner.transform.SetParent(canvasGo.transform, false);
        var bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.anchorMin = new Vector2(0f, 1f);
        bannerRect.anchorMax = new Vector2(1f, 1f);
        bannerRect.pivot = new Vector2(0.5f, 1f);
        bannerRect.sizeDelta = new Vector2(0f, 132f);
        banner.GetComponent<Image>().color = new Color(0.07f, 0.04f, 0.02f, 0.58f);

        titleText = MakeText(banner.transform, "Title", 40, FontStyle.Bold, new Vector2(0f, -18f), 48f);
        detailText = MakeText(banner.transform, "Detail", 26, FontStyle.Normal, new Vector2(0f, -72f), 40f);
    }

    Text MakeText(Transform parent, string name, int size, FontStyle style, Vector2 offset, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = offset;
        rect.sizeDelta = new Vector2(-80f, height);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1f, 0.96f, 0.88f);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    void SetCaption(string title, string detail)
    {
        if (titleText != null)
            titleText.text = title;
        if (detailText != null)
            detailText.text = detail;
    }

    void ClearActors()
    {
        truckOn = false;
        truck = null;
        truckShadow = null;
        women.Clear();
        queues[0].Clear();
        queues[1].Clear();
        puffs.Clear();
        for (int i = 0; i < hoses.Length; i++)
        {
            hoses[i].drop = 0f;
            hoses[i].segments.Clear();
            hoses[i].stream.Clear();
        }

        for (int i = worldRoot.childCount - 1; i >= 0; i--)
            Destroy(worldRoot.GetChild(i).gameObject);
    }

    Sprite SpriteOf(string name)
    {
        return Resources.Load<Sprite>("Cutscene/" + name);
    }

    static Sprite MakeBlobSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        float radius = (size - 1) * 0.5f;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(radius, radius)) / radius;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite MakeCapsuleSprite()
    {
        const int w = 32;
        const int h = 12;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        float cy = (h - 1) * 0.5f;
        float radius = cy;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float clampedX = Mathf.Clamp(x, radius, w - 1f - radius);
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(clampedX, cy)) / radius;
                float a = Mathf.Clamp01(1f - d);
                pixels[y * w + x] = new Color(1f, 1f, 1f, a * a);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite MakeColumnSprite()
    {
        const int w = 16;
        const int h = 32;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f;
                float edge = Mathf.Clamp01(1f - Mathf.Abs(nx));
                pixels[y * w + x] = new Color(1f, 1f, 1f, edge);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum PlayPhase
{
    Cutscene,
    Choose,
    Fight,
    Victory,
    Defeat
}

public partial class StreetCutscene
{
    const int PlayerHealth = 1400;
    const int EnemyHealth = 80;
    const float PunchReach = 0.075f;
    const float ThrowReach = 0.125f;

    PlayPhase phase = PlayPhase.Cutscene;
    int choiceIndex;
    Woman playerWoman;
    Sprite poseThrow;
    Sprite posePunch;
    Sprite poseReady;
    Sprite poseCharge;
    Sprite poseHit;
    Sprite poseFall;
    Sprite poseKo;
    Sprite poseVictory;
    Sprite arrowSprite;
    Sprite barSprite;
    float dodgeTimer;
    float dodgeCooldown;
    float dustTimer;
    GameObject victoryRoot;
    RectTransform[] starRects;
    Image[] starImages;
    int victoryStars;
    float starClock;
    static Sprite starSprite;

    void BeginChoice()
    {
        LoadFightArt();
        choiceIndex = 0;
        int seen = 0;
        for (int i = 0; i < women.Count; i++)
        {
            Woman woman = women[i];
            woman.selectable = woman.line == 0;
            woman.hp = EnemyHealth;
            woman.isPlayer = false;
            woman.ko = false;
            woman.action = "";
            if (!woman.selectable)
                continue;
            woman.arrow = MakeMarker(arrowSprite, new Color(1f, 0.92f, 0.35f, 1f));
            if (seen == 0)
                choiceIndex = i;
            seen++;
        }

        phase = PlayPhase.Choose;
        SetCaption("Choose your woman", "Left and Right to move. Enter or click a front-row woman.");
    }

    void LoadFightArt()
    {
        if (posePunch != null)
            return;
        poseThrow = SpriteOf("fight_throw");
        posePunch = SpriteOf("fight_punch");
        poseReady = SpriteOf("fight_ready");
        poseCharge = SpriteOf("fight_charge");
        poseHit = SpriteOf("fight_hit");
        poseFall = SpriteOf("fight_fall");
        poseKo = SpriteOf("fight_ko");
        poseVictory = SpriteOf("victory_cheer");
        arrowSprite = MakeArrowSprite();
        barSprite = column;
    }

    void UpdateChoice(Keyboard keyboard)
    {
        if (keyboard != null)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                StepChoice(-1);
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                StepChoice(1);
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame)
                ConfirmChoice(ChoiceAt(choiceIndex));
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            Woman picked = WomanUnderCursor(mouse, true);
            if (picked != null)
                ConfirmChoice(picked);
        }
    }

    void StepChoice(int direction)
    {
        List<int> ids = SelectableIds();
        if (ids.Count == 0)
            return;
        int current = ids.IndexOf(choiceIndex);
        if (current < 0)
            current = 0;
        current = (current + direction + ids.Count) % ids.Count;
        choiceIndex = ids[current];
    }

    Woman ChoiceAt(int index)
    {
        if (index < 0 || index >= women.Count || !women[index].selectable)
            return SelectableIds().Count > 0 ? women[SelectableIds()[0]] : null;
        return women[index];
    }

    List<int> SelectableIds()
    {
        var ids = new List<int>();
        for (int i = 0; i < women.Count; i++)
        {
            if (women[i].selectable)
                ids.Add(i);
        }
        return ids;
    }

    void ConfirmChoice(Woman woman)
    {
        if (woman == null || phase != PlayPhase.Choose)
            return;

        playerWoman = woman;
        for (int i = 0; i < women.Count; i++)
        {
            Woman other = women[i];
            other.isPlayer = other == woman;
            other.hp = other.isPlayer ? PlayerHealth : EnemyHealth;
            other.attackCooldown = other.isPlayer ? 0f : Random.Range(0.45f, 1.25f);
            other.selectable = false;
            if (other.arrow != null)
                other.arrow.enabled = false;
            CreateHealthBar(other);
        }

        phase = PlayPhase.Fight;
        dodgeTimer = 0f;
        dodgeCooldown = 0f;
        SetCaption("Fight", "WASD or arrows move. J punch. K throw. Shift dodge.");
    }

    void UpdateFight(Keyboard keyboard)
    {
        if (playerWoman == null || phase != PlayPhase.Fight)
            return;

        float dt = Time.deltaTime;
        TickActions(dt);
        if (dodgeTimer > 0f)
            dodgeTimer -= dt;
        if (dodgeCooldown > 0f)
            dodgeCooldown -= dt;

        Vector2 move = Vector2.zero;
        bool punch = false;
        bool toss = false;
        bool dodge = false;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                move.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                move.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                move.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                move.y += 1f;
            punch = keyboard.jKey.wasPressedThisFrame;
            toss = keyboard.kKey.wasPressedThisFrame;
            dodge = keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            punch = true;

        if (!playerWoman.ko)
        {
            if (playerWoman.attackCooldown > 0f)
                playerWoman.attackCooldown -= dt;

            if (dodge && dodgeCooldown <= 0f && move.sqrMagnitude > 0.01f)
            {
                playerWoman.pos += move.normalized * 0.07f;
                playerWoman.faceRight = move.x >= 0f;
                dodgeTimer = 0.38f;
                dodgeCooldown = 0.7f;
                playerWoman.action = "dodge";
                playerWoman.actionTimer = 0.2f;
                playerWoman.walking = false;
                SpawnFightSmoke(playerWoman.pos, 3);
            }
            else if (playerWoman.actionTimer <= 0f)
            {
                if (move.sqrMagnitude > 0.01f)
                {
                    playerWoman.pos += move.normalized * 0.16f * dt;
                    playerWoman.faceRight = move.x >= 0f;
                    playerWoman.walking = true;
                }
                else
                {
                    playerWoman.walking = false;
                }

                if (toss)
                    TryAttack(playerWoman, true);
                else if (punch)
                    TryAttack(playerWoman, false);
            }

            playerWoman.pos.x = Mathf.Clamp(playerWoman.pos.x, 0.30f, 0.82f);
            playerWoman.pos.y = Mathf.Clamp(playerWoman.pos.y, 0.08f, 0.34f);
        }

        for (int i = 0; i < women.Count; i++)
        {
            if (!women[i].isPlayer)
                UpdateEnemy(women[i], dt);
        }

        dustTimer -= dt;
        if (dustTimer <= 0f)
        {
            dustTimer = 0.18f;
            for (int i = 0; i < women.Count; i++)
            {
                Woman woman = women[i];
                if (woman.ko)
                    continue;
                if (woman.walking || woman.action == "punch" || woman.action == "throw" || woman.action == "dodge")
                    SpawnFightSmoke(woman.pos, 1);
            }
        }

        camLookTarget = playerWoman.pos;
        camViewTarget = FullViewHeight() * 0.52f;

        if (playerWoman.ko)
            FinishFight(false);
        else if (AllEnemiesDown())
            FinishFight(true);
    }

    void TickActions(float dt)
    {
        for (int i = 0; i < women.Count; i++)
        {
            Woman woman = women[i];
            if (woman.flash > 0f)
                woman.flash -= dt;
            if (woman.actionTimer > 0f)
            {
                woman.actionTimer -= dt;
                if (woman.actionTimer <= 0f)
                    woman.action = woman.ko ? "ko" : "";
            }

            if (woman.flash > 0f)
                woman.body.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.4f), woman.flash / 0.16f);
            else
                woman.body.color = Color.white;
        }
    }

    void UpdateEnemy(Woman enemy, float dt)
    {
        if (enemy.ko || playerWoman == null || playerWoman.ko)
        {
            enemy.walking = false;
            return;
        }

        if (enemy.actionTimer > 0f)
        {
            enemy.walking = false;
            return;
        }

        if (enemy.attackCooldown > 0f)
            enemy.attackCooldown -= dt;

        Vector2 toPlayer = playerWoman.pos - enemy.pos;
        float distance = toPlayer.magnitude;
        enemy.faceRight = toPlayer.x >= 0f;
        float reach = PunchReach * 0.92f;
        if (distance > reach)
        {
            enemy.walking = true;
            enemy.pos += toPlayer.normalized * 0.10f * dt;
            enemy.pos.x = Mathf.Clamp(enemy.pos.x, 0.28f, 0.84f);
            enemy.pos.y = Mathf.Clamp(enemy.pos.y, 0.07f, 0.36f);
            Separate(enemy);
        }
        else
        {
            enemy.walking = false;
            if (enemy.attackCooldown <= 0f)
            {
                bool heavy = Random.value < 0.3f;
                enemy.action = heavy ? "throw" : "punch";
                enemy.actionTimer = 0.32f;
                enemy.attackCooldown = Random.Range(1.35f, 2.15f);
                SpawnFightSmoke(enemy.pos, heavy ? 3 : 2);
                Hurt(playerWoman, heavy ? 12 : 7);
            }
        }
    }

    void TryAttack(Woman attacker, bool heavy)
    {
        if (attacker.ko || attacker.actionTimer > 0f || attacker.attackCooldown > 0f)
            return;

        float reach = heavy ? ThrowReach : PunchReach;
        Woman target = NearestFoe(attacker, reach);
        if (target != null)
            attacker.faceRight = target.pos.x >= attacker.pos.x;
        attacker.action = heavy ? "throw" : "punch";
        attacker.actionTimer = heavy ? 0.38f : 0.28f;
        attacker.attackCooldown = heavy ? 0.7f : 0.42f;
        attacker.walking = false;
        SpawnFightSmoke(attacker.pos, heavy ? 4 : 2);
        if (target != null)
            Hurt(target, heavy ? 420 : 280);
    }

    void Hurt(Woman target, int amount)
    {
        if (target.ko)
            return;
        if (target.isPlayer && dodgeTimer > 0f)
            return;

        target.hp = Mathf.Max(0, target.hp - amount);
        target.flash = 0.16f;
        target.walking = false;
        if (target.hp <= 0)
        {
            target.ko = true;
            target.action = "fall";
            target.actionTimer = 0.42f;
            target.pos.x += Random.Range(-0.025f, 0.025f);
            SpawnFightSmoke(target.pos, 5);
            return;
        }

        target.action = "hit";
        target.actionTimer = 0.22f;
        SpawnFightSmoke(target.pos, 2);
        Woman from = target.isPlayer ? NearestFoe(target, 1f) : playerWoman;
        if (from != null)
        {
            Vector2 away = target.pos - from.pos;
            if (away.sqrMagnitude < 0.0001f)
                away = Vector2.right;
            target.pos += away.normalized * 0.018f;
        }
    }

    Woman NearestFoe(Woman from, float reach)
    {
        Woman best = null;
        float bestDistance = reach;
        for (int i = 0; i < women.Count; i++)
        {
            Woman other = women[i];
            if (other == from || other.ko || other.isPlayer == from.isPlayer)
                continue;
            float distance = Vector2.Distance(from.pos, other.pos);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = other;
            }
        }
        return best;
    }

    void Separate(Woman enemy)
    {
        for (int i = 0; i < women.Count; i++)
        {
            Woman other = women[i];
            if (other == enemy || other.ko)
                continue;
            Vector2 gap = enemy.pos - other.pos;
            float distance = gap.magnitude;
            if (distance < 0.045f && distance > 0.0001f)
                enemy.pos += gap.normalized * (0.045f - distance) * 0.35f;
        }
    }

    bool AllEnemiesDown()
    {
        for (int i = 0; i < women.Count; i++)
        {
            if (!women[i].isPlayer && !women[i].ko)
                return false;
        }
        return playerWoman != null;
    }

    void FinishFight(bool won)
    {
        phase = won ? PlayPhase.Victory : PlayPhase.Defeat;
        for (int i = 0; i < women.Count; i++)
            women[i].walking = false;

        SpawnFightSmoke(playerWoman.pos, won ? 4 : 6);
        if (won)
        {
            playerWoman.action = "victory";
            playerWoman.actionTimer = 0f;
            for (int i = 0; i < women.Count; i++)
            {
                if (!women[i].isPlayer)
                    women[i].action = "ko";
            }
            ShowVictory();
        }
        else
        {
            playerWoman.ko = true;
            playerWoman.action = "ko";
            SetCaption("Defeated", "The crowd overwhelmed you. Press R to try again.");
        }
    }

    void SpawnFightSmoke(Vector2 normalized, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (puffs.Count > 42)
                return;

            var go = new GameObject("Smoke");
            go.transform.SetParent(worldRoot, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = blob;
            renderer.sharedMaterial = unlit;
            float gray = Random.Range(0.58f, 0.8f);
            renderer.color = new Color(gray, gray * 0.93f, gray * 0.84f, 0.55f);
            renderer.sortingOrder = SortOrder(normalized.y) + 5;
            Vector2 spot = normalized + new Vector2(Random.Range(-0.015f, 0.015f), Random.Range(0f, 0.012f));
            go.transform.position = ToWorld(spot);
            float scale = Random.Range(0.85f, 1.5f) * Depth(normalized.y);
            go.transform.localScale = new Vector3(scale, scale * Random.Range(0.5f, 0.8f), 1f);
            puffs.Add(new Puff
            {
                renderer = renderer,
                life = Random.Range(0.6f, 1.2f),
                velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.35f, 0.95f), 0f),
                strength = Random.Range(0.42f, 0.68f),
                grow = Random.Range(0.7f, 1.5f),
            });
        }
    }

    Sprite FightFrame(Woman woman)
    {
        if (phase != PlayPhase.Fight && phase != PlayPhase.Victory && phase != PlayPhase.Defeat)
            return null;
        if (woman.action == "victory" && poseVictory != null)
            return poseVictory;
        if (woman.ko && woman.action != "fall")
            return poseKo != null ? poseKo : woman.stand;
        if (woman.action == "punch" && posePunch != null)
            return posePunch;
        if (woman.action == "throw" && poseCharge != null)
            return poseCharge;
        if (woman.action == "throw" && poseThrow != null)
            return poseThrow;
        if (woman.action == "hit" && poseHit != null)
            return poseHit;
        if (woman.action == "fall" && poseFall != null)
            return poseFall;
        if (woman.action == "ko" && poseKo != null)
            return poseKo;
        if (woman.isPlayer && phase == PlayPhase.Fight && !woman.walking && poseReady != null)
            return poseReady;
        return null;
    }

    void PlaceFightMarkers()
    {
        if (phase == PlayPhase.Cutscene)
            return;

        for (int i = 0; i < women.Count; i++)
        {
            Woman woman = women[i];
            if (woman.arrow != null)
            {
                bool show = phase == PlayPhase.Choose && woman.selectable;
                woman.arrow.enabled = show;
                if (show)
                {
                    bool selected = i == choiceIndex;
                    float bob = Mathf.Sin(Time.time * 6f + woman.phase) * 0.06f;
                    Vector3 head = woman.body.bounds.center;
                    head.y = woman.body.bounds.max.y + 0.28f + bob + (selected ? 0.08f : 0f);
                    woman.arrow.transform.position = head;
                    float scale = selected ? 0.55f : 0.38f;
                    woman.arrow.transform.localScale = new Vector3(scale, scale, 1f);
                    woman.arrow.color = selected
                        ? new Color(1f, 0.82f, 0.15f, 1f)
                        : new Color(1f, 1f, 1f, 0.9f);
                    woman.arrow.sortingOrder = 4000;
                }
            }

            if (woman.hpBack == null)
                continue;
            bool bars = phase == PlayPhase.Fight || phase == PlayPhase.Victory || phase == PlayPhase.Defeat;
            woman.hpBack.enabled = bars;
            woman.hpFill.enabled = bars && woman.hp > 0;
            if (!bars)
                continue;

            float maxHp = woman.isPlayer ? PlayerHealth : EnemyHealth;
            float fraction = Mathf.Clamp01(woman.hp / maxHp);
            Vector3 bar = woman.body.bounds.center;
            bar.y = woman.body.bounds.max.y + 0.18f;
            float width = 1.15f;
            float spriteW = Mathf.Max(0.01f, barSprite.bounds.size.x);
            float spriteH = Mathf.Max(0.01f, barSprite.bounds.size.y);
            woman.hpBack.transform.position = bar;
            woman.hpBack.transform.localScale = new Vector3(width / spriteW, 0.16f / spriteH, 1f);
            woman.hpBack.sortingOrder = woman.body.sortingOrder + 30;
            float fillWidth = width * 0.92f * fraction;
            woman.hpFill.transform.localScale = new Vector3(fillWidth / spriteW, 0.1f / spriteH, 1f);
            woman.hpFill.transform.position = bar + Vector3.left * ((width * 0.92f - fillWidth) * 0.5f);
            woman.hpFill.sortingOrder = woman.body.sortingOrder + 31;
            woman.hpFill.color = fraction > 0.45f
                ? new Color(0.35f, 0.85f, 0.32f)
                : new Color(0.9f, 0.25f, 0.18f);
        }
    }

    void CreateHealthBar(Woman woman)
    {
        woman.hpBack = MakeMarker(barSprite, new Color(0.08f, 0.05f, 0.04f, 0.9f));
        woman.hpFill = MakeMarker(barSprite, new Color(0.35f, 0.85f, 0.32f, 1f));
    }

    SpriteRenderer MakeMarker(Sprite sprite, Color color)
    {
        var go = new GameObject("Marker");
        go.transform.SetParent(worldRoot, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = unlit;
        renderer.color = color;
        renderer.enabled = false;
        return renderer;
    }

    Woman WomanUnderCursor(Mouse mouse, bool selectableOnly)
    {
        Vector3 screen = mouse.position.ReadValue();
        screen.z = Mathf.Abs(cam.transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(screen);
        Woman best = null;
        float bestDistance = 2.2f;
        for (int i = 0; i < women.Count; i++)
        {
            Woman woman = women[i];
            if (selectableOnly && !woman.selectable)
                continue;
            float distance = Vector2.Distance(world, woman.root.position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = woman;
            }
        }
        return best;
    }

    void ShowVictory()
    {
        HideVictory();
        if (hudCanvas == null || poseVictory == null)
            return;

        victoryRoot = new GameObject("Victory", typeof(RectTransform), typeof(Image));
        victoryRoot.transform.SetParent(hudCanvas.transform, false);
        var backdrop = victoryRoot.GetComponent<RectTransform>();
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = Vector2.zero;
        backdrop.offsetMax = Vector2.zero;
        victoryRoot.GetComponent<Image>().color = new Color(0.05f, 0.03f, 0.02f, 0.62f);

        var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        portrait.transform.SetParent(victoryRoot.transform, false);
        var rect = portrait.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(480f, 640f);
        rect.anchoredPosition = new Vector2(0f, -70f);
        var image = portrait.GetComponent<Image>();
        image.sprite = poseVictory;
        image.preserveAspect = true;
        image.color = Color.white;

        victoryStars = RateVictory();
        starClock = 0f;
        if (starSprite == null)
            starSprite = MakeStarSprite();
        starRects = new RectTransform[3];
        starImages = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var star = new GameObject("Star", typeof(RectTransform), typeof(Image));
            star.transform.SetParent(victoryRoot.transform, false);
            var starRect = star.GetComponent<RectTransform>();
            starRect.anchorMin = new Vector2(0.5f, 1f);
            starRect.anchorMax = new Vector2(0.5f, 1f);
            starRect.pivot = new Vector2(0.5f, 0.5f);
            starRect.sizeDelta = new Vector2(118f, 118f);
            starRect.anchoredPosition = new Vector2((i - 1) * 142f, -206f);
            starRect.localScale = Vector3.one * 0.72f;
            var starImage = star.GetComponent<Image>();
            starImage.sprite = starSprite;
            starImage.color = new Color(0.32f, 0.27f, 0.2f, 0.95f);
            starRects[i] = starRect;
            starImages[i] = starImage;
        }

        string word = victoryStars == 3 ? "Three stars" : victoryStars == 2 ? "Two stars" : "One star";
        SetCaption("Victory", word + ". Press R to play again.");
    }

    int RateVictory()
    {
        if (playerWoman == null)
            return 1;
        float left = playerWoman.hp / (float)PlayerHealth;
        if (left >= 0.6f)
            return 3;
        if (left >= 0.25f)
            return 2;
        return 1;
    }

    void AnimateVictoryStars()
    {
        if (starRects == null)
            return;

        starClock += Time.deltaTime;
        for (int i = 0; i < starRects.Length; i++)
        {
            if (starRects[i] == null)
                continue;

            bool earned = i < victoryStars;
            float start = 0.2f + i * 0.32f;
            float t = Mathf.Clamp01((starClock - start) / 0.38f);
            if (!earned)
            {
                starRects[i].localScale = Vector3.one * 0.78f;
                continue;
            }

            if (t <= 0f)
            {
                starRects[i].localScale = Vector3.one * 0.72f;
                continue;
            }

            float scale = t >= 1f ? 1f + Mathf.Sin(starClock * 2.6f + i) * 0.045f : EaseOutBack(t);
            starRects[i].localScale = Vector3.one * scale;
            starImages[i].color = Color.Lerp(new Color(0.32f, 0.27f, 0.2f, 0.95f), new Color(1f, 0.84f, 0.16f, 1f), Mathf.Clamp01(t * 2f));
        }
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    void HideVictory()
    {
        if (victoryRoot != null)
            Destroy(victoryRoot);
        victoryRoot = null;
        starRects = null;
        starImages = null;
    }

    static Sprite MakeStarSprite()
    {
        const int size = 128;
        var verts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * 0.5f - i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? 0.46f : 0.19f;
            verts[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius, 0.5f + Mathf.Sin(angle) * radius);
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / size;
                float py = (y + 0.5f) / size;
                pixels[y * size + x] = PointInPolygon(px, py, verts) ? Color.white : Color.clear;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static bool PointInPolygon(float x, float y, Vector2[] verts)
    {
        bool inside = false;
        for (int i = 0, j = verts.Length - 1; i < verts.Length; j = i++)
        {
            float yi = verts[i].y;
            float yj = verts[j].y;
            if ((yi > y) == (yj > y))
                continue;
            float xi = verts[i].x;
            float xj = verts[j].x;
            if (x < (xj - xi) * (y - yi) / (yj - yi) + xi)
                inside = !inside;
        }
        return inside;
    }

    static Sprite MakeArrowSprite()
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size;
                float ny = (y + 0.5f) / size;
                float half = Mathf.Lerp(0.08f, 0.46f, ny);
                float alpha = Mathf.Abs(nx - 0.5f) < half ? 1f : 0f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 1f), 100f);
    }
}

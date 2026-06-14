using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using SmartFarm.Core;
using SmartFarm.Player;
using SmartFarm.Sensor;
using SmartFarm.UI;  // WorldDisplay

public static class SceneBuilder
{
    // ── 공간 상수 ─────────────────────────────────────────────────────
    //   컨트롤룸  Z[0  ~ 11]
    //   유리문    Z = 11
    //   재배실    Z[11 ~ 24]
    //   전체      X[-6~6]  Y[0~4]  Z[0~24]
    const float W     = 12f;
    const float H     = 4f;
    const float DIV_Z = 11f;
    const float LEN   = 24f;

    // ── 재질 캐시 ─────────────────────────────────────────────────────
    static Material mWall, mFloor, mCeil, mDesk, mShelf,
                    mMetal, mPlant, mPlantL, mPlantY, mPot,
                    mScreen, mGrow, mGlass,
                    mFruitRed, mFruitOrg, mCalyx;

    // ═══════════════════════════════════════════════════════════════
    [MenuItem("SmartFarm/Build Scene")]
    public static void BuildScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.Contains("MainScene"))
            scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        BuildMaterials();

        Camera cam = Camera.main;
        if (cam != null) cam.transform.SetParent(null);

        // 기존 SmartFarm 오브젝트 전부 삭제
        foreach (var n in new[] {
            "SmartFarm", "Greenhouse", "Room1_ControlRoom", "Room2_PlantRoom",
            "DividingDoorSystem", "Player", "SmartFarm_Lights", "GameManager"
        })
        {
            var g = GameObject.Find(n);
            if (g != null) Object.DestroyImmediate(g);
        }

        // 실내 어두운 앰비언트
        RenderSettings.ambientMode  = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.01f, 0.02f, 0.04f);
        RenderSettings.fog          = false;

        // 씬 빌드
        var root = new GameObject("SmartFarm");
        BuildShell(root.transform);
        BuildControlRoom(root.transform);
        BuildDivider(root.transform);
        BuildPlantRoom(root.transform);
        BuildLights(root.transform);
        BuildCCTV(root.transform);
        BuildPlayer(ref cam);
        BuildGameManager();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[SmartFarm] Scene built successfully.");
    }

    // ═══════════════════════════════════════════════════════════════
    // MATERIALS
    // ═══════════════════════════════════════════════════════════════
    static void BuildMaterials()
    {
        mWall  = Lit("Mat_Wall",   new Color(0.07f, 0.10f, 0.15f), 0.20f, 0.0f);
        mFloor = Lit("Mat_Floor",  new Color(0.10f, 0.13f, 0.16f), 0.60f, 0.0f);
        mCeil  = Lit("Mat_Ceil",   new Color(0.04f, 0.05f, 0.08f), 0.10f, 0.0f);
        mDesk  = Lit("Mat_Desk",   new Color(0.09f, 0.11f, 0.14f), 0.70f, 0.3f);
        mShelf = Lit("Mat_Shelf",  new Color(0.08f, 0.10f, 0.13f), 0.60f, 0.5f);
        mMetal  = Lit("Mat_Metal",   new Color(0.15f, 0.18f, 0.22f), 0.90f, 0.9f);
        mPlant  = Lit("Mat_Plant",   new Color(0.06f, 0.35f, 0.09f), 0.10f, 0.0f);
        mPlantL = Lit("Mat_PlantL",  new Color(0.16f, 0.62f, 0.14f), 0.15f, 0.0f);
        mPlantY = Lit("Mat_PlantY",  new Color(0.42f, 0.75f, 0.20f), 0.10f, 0.0f);
        mPot      = Lit("Mat_Pot",      new Color(0.38f, 0.22f, 0.10f), 0.05f, 0.0f);
        mFruitRed = Lit("Mat_FruitRed", new Color(0.88f, 0.08f, 0.06f), 0.45f, 0.0f);
        mFruitOrg = Lit("Mat_FruitOrg", new Color(0.96f, 0.50f, 0.05f), 0.40f, 0.0f);
        mCalyx    = Lit("Mat_Calyx",    new Color(0.12f, 0.72f, 0.10f), 0.12f, 0.0f);

        mScreen = Lit("Mat_Screen", new Color(0.01f, 0.04f, 0.12f), 0.9f, 0.0f);
        mScreen.EnableKeyword("_EMISSION");
        mScreen.SetColor("_EmissionColor", new Color(0f, 0.5f, 1.0f) * 2.8f);

        mGrow = Lit("Mat_GrowLight", new Color(0.05f, 0.08f, 0.18f), 0.5f, 0.0f);
        mGrow.EnableKeyword("_EMISSION");
        mGrow.SetColor("_EmissionColor", new Color(0.55f, 0.75f, 1.0f) * 5f);

        mGlass = Lit("Mat_Glass", new Color(0.35f, 0.62f, 0.92f, 0.28f), 0.95f, 0.0f);
        mGlass.SetFloat("_Surface", 1f);
        mGlass.SetFloat("_Blend",   0f);
        mGlass.SetOverrideTag("RenderType", "Transparent");
        mGlass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mGlass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mGlass.SetInt("_ZWrite", 0);
        mGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mGlass.renderQueue = 3000;

        AssetDatabase.SaveAssets();
    }

    static Material Lit(string name, Color col, float smooth, float metal)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic",   metal);
        return m;
    }

    // ═══════════════════════════════════════════════════════════════
    // SHELL
    // ═══════════════════════════════════════════════════════════════
    static void BuildShell(Transform root)
    {
        var t = Child(root, "Shell");
        float hw = W * 0.5f, hl = LEN * 0.5f;

        Cube("Floor",      t, V(0,      -0.05f,     hl),    V(W,    0.1f,  LEN),  mFloor, col: true);
        Cube("Ceiling",    t, V(0,  H + 0.05f,      hl),    V(W,    0.1f,  LEN),  mCeil,  col: true);
        Cube("Wall_Back",  t, V(0,  H * 0.5f,    -0.05f),   V(W,    H,     0.1f), mWall,  col: true);
        Cube("Wall_Front", t, V(0,  H * 0.5f, LEN+0.05f),   V(W,    H,     0.1f), mWall,  col: true);
        Cube("Wall_Left",  t, V(-hw-0.05f, H*0.5f,  hl),    V(0.1f, H,     LEN),  mWall,  col: true);
        Cube("Wall_Right", t, V( hw+0.05f, H*0.5f,  hl),    V(0.1f, H,     LEN),  mWall,  col: true);
    }

    // ═══════════════════════════════════════════════════════════════
    // CONTROL ROOM  Z[0 ~ 11]
    // ═══════════════════════════════════════════════════════════════
    static void BuildControlRoom(Transform root)
    {
        var t = Child(root, "Room1_ControlRoom");

        // ── 왼쪽 벽 대형 모니터 ───────────────────────────────────
        float monZ = 4.5f;
        Cube("MonFrame",  t, V(-5.82f, 2.2f, monZ), V(0.06f, 2.8f, 4.6f), mMetal);
        Cube("MonScreen", t, V(-5.76f, 2.2f, monZ), V(0.06f, 2.5f, 4.2f), mScreen);

        // 오른쪽 벽 보조 패널
        Cube("SubPanelA", t, V(5.82f, 2.6f, 2.5f), V(0.06f, 1.4f, 2.2f), mScreen);
        Cube("SubPanelB", t, V(5.82f, 1.6f, 6.5f), V(0.06f, 1.0f, 1.8f), mScreen);

        // ── 컨트롤 데스크 ─────────────────────────────────────────
        float dx = -2.2f, dz = 4.5f;
        Cube("Desk_Top",  t, V(dx,       0.88f, dz),         V(1.1f, 0.07f, 3.2f), mDesk, col: true);
        Cube("Desk_BodyL",t, V(dx-0.52f, 0.44f, dz),         V(0.07f,0.88f, 3.2f), mDesk, col: true);
        Cube("Desk_LegF", t, V(dx,       0.44f, dz - 1.55f), V(1.1f, 0.88f, 0.07f),mDesk, col: true);
        Cube("Desk_LegB", t, V(dx,       0.44f, dz + 1.55f), V(1.1f, 0.88f, 0.07f),mDesk, col: true);

        // 데스크 모니터 3개
        for (int i = -1; i <= 1; i++)
        {
            float mz = dz + i * 0.95f;
            Cube($"DskMon_{i}",       t, V(dx-0.58f, 1.45f, mz), V(0.04f, 0.58f, 0.80f), mScreen);
            Cube($"DskStand_{i}",     t, V(dx-0.55f, 1.12f, mz), V(0.04f, 0.50f, 0.04f), mMetal);
            Cube($"DskStandBase_{i}", t, V(dx-0.56f, 0.91f, mz), V(0.08f, 0.04f, 0.24f), mMetal);
        }
        Cube("Keyboard", t, V(dx-0.22f, 0.93f, dz), V(0.03f, 0.03f, 1.6f), mDesk);

        // 의자
        Cube("ChSeat", t, V(dx+0.65f, 0.52f, dz),       V(0.55f, 0.06f, 0.55f), mDesk, col: true);
        Cube("ChBack", t, V(dx+0.65f, 0.90f, dz+0.26f), V(0.55f, 0.78f, 0.05f), mDesk);
        Cube("ChLegFL",t, V(dx+0.38f, 0.26f, dz-0.26f), V(0.05f, 0.52f, 0.05f), mMetal);
        Cube("ChLegFR",t, V(dx+0.92f, 0.26f, dz-0.26f), V(0.05f, 0.52f, 0.05f), mMetal);
        Cube("ChLegBL",t, V(dx+0.38f, 0.26f, dz+0.26f), V(0.05f, 0.52f, 0.05f), mMetal);
        Cube("ChLegBR",t, V(dx+0.92f, 0.26f, dz+0.26f), V(0.05f, 0.52f, 0.05f), mMetal);

        // 바닥 LED 라인
        float crMid = DIV_Z * 0.5f;
        Cube("LED_FL", t, V(-5.78f, 0.02f, crMid), V(0.05f, 0.03f, DIV_Z - 0.5f), mGrow);
        Cube("LED_FR", t, V( 5.78f, 0.02f, crMid), V(0.05f, 0.03f, DIV_Z - 0.5f), mGrow);

        // 천장 라이트 패널
        Cube("CeilL1", t, V(-2.5f, H-0.03f, 5f), V(0.6f, 0.03f, 5.5f), mGrow);
        Cube("CeilL2", t, V( 2.5f, H-0.03f, 5f), V(0.6f, 0.03f, 5.5f), mGrow);
    }

    // ═══════════════════════════════════════════════════════════════
    // DIVIDER – 유리 슬라이딩 도어
    // ═══════════════════════════════════════════════════════════════
    static void BuildDivider(Transform root)
    {
        var go = new GameObject("DividingDoorSystem");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(0, 0, DIV_Z);
        var t = go.transform;

        Cube("DivWall_L",   t, V(-4.5f, H*0.5f, 0), V(3.0f,  H,     0.28f), mWall, col: true);
        Cube("DivWall_R",   t, V( 4.5f, H*0.5f, 0), V(3.0f,  H,     0.28f), mWall, col: true);
        Cube("DivWall_Top", t, V( 0f,   3.625f, 0),  V(6.0f,  0.75f, 0.28f), mWall, col: true);

        Cube("Frame_L", t, V(-3.06f, 1.5f,  0), V(0.12f, 3.0f,  0.38f), mMetal);
        Cube("Frame_R", t, V( 3.06f, 1.5f,  0), V(0.12f, 3.0f,  0.38f), mMetal);
        Cube("Frame_T", t, V( 0f,    3.07f, 0), V(6.14f, 0.12f, 0.38f), mMetal);
        Cube("Frame_B", t, V( 0f,    0.01f, 0), V(6.0f,  0.02f, 0.38f), mMetal);

        var panelL = Cube("DoorPanel_L", t, V(-1.5f, 1.5f, 0), V(3.0f, 3.0f, 0.07f), mGlass, col: true);
        var panelR = Cube("DoorPanel_R", t, V( 1.5f, 1.5f, 0), V(3.0f, 3.0f, 0.07f), mGlass, col: true);

        Cube("HandleL",  t, V(-0.10f, 1.5f, -0.12f), V(0.04f, 1.0f, 0.04f), mMetal);
        Cube("HandleR",  t, V( 0.10f, 1.5f, -0.12f), V(0.04f, 1.0f, 0.04f), mMetal);
        Cube("SecPad",   t, V(-3.3f, 1.60f, -0.18f), V(0.04f, 0.35f, 0.28f), mScreen);
        Cube("SecLight", t, V(-3.3f, 2.05f, -0.18f), V(0.04f, 0.08f, 0.08f), mGrow);

        var door = go.AddComponent<SlidingDoor>();
        var so   = new SerializedObject(door);
        so.FindProperty("_panelL").objectReferenceValue   = panelL.transform;
        so.FindProperty("_panelR").objectReferenceValue   = panelR.transform;
        so.FindProperty("_detectionRadius").floatValue    = 4f;
        so.FindProperty("_slideDistance").floatValue      = 2.8f;
        so.FindProperty("_slideSpeed").floatValue         = 3f;
        so.ApplyModifiedProperties();
    }

    // ═══════════════════════════════════════════════════════════════
    // PLANT ROOM  Z[DIV_Z ~ LEN]
    // ═══════════════════════════════════════════════════════════════
    static void BuildPlantRoom(Transform root)
    {
        var t = Child(root, "Room2_PlantRoom");
        t.position = new Vector3(0, 0, DIV_Z);

        float roomLen = LEN - DIV_Z;   // 13 m
        float rackLen = roomLen - 1f;  // 12 m

        // 좌·우 연속 재배 선반
        BuildRack(t, -5.15f, rackLen, leftSide: true);
        BuildRack(t,  5.15f, rackLen, leftSide: false);

        // 중앙 통로 천장 LED
        Cube("WalkwayCeil", t, V(0, H-0.03f, roomLen*0.5f), V(2.0f, 0.03f, roomLen), mGrow);

        // ── 재배실 입구 좌측 컨트롤 콘솔 ─────────────────────────
        float cx = -3.0f, cz = 1.0f;
        Cube("Console_Body",  t, V(cx, 0.65f, cz),       V(0.9f, 1.3f, 0.55f), mDesk, col: true);
        Cube("Console_Top",   t, V(cx, 1.32f, cz),       V(0.92f,0.04f,0.57f), mMetal);
        Cube("Console_Scr",   t, V(cx, 1.72f, cz-0.29f), V(0.88f,0.72f,0.04f), mScreen);
        Cube("Console_Frame", t, V(cx, 1.72f, cz-0.27f), V(0.92f,0.76f,0.04f), mMetal);

        // F1~F5 버튼 인디케이터 (콘솔 아래 5개 점등)
        for (int fi = 0; fi < 5; fi++)
        {
            float bz = cz - 0.18f + fi * 0.09f;
            Cube($"FBtn_{fi+1}", t, V(cx - 0.43f, 1.28f, bz), V(0.06f, 0.05f, 0.06f), mGrow);
        }

        // ── 재배실 끝 벽 대형 현황판 ──────────────────────────────
        float farZ = roomLen - 0.12f;
        Cube("WallDisp_Frame",  t, V(0, 2.15f, farZ),       V(4.2f, 2.1f, 0.07f), mMetal);
        Cube("WallDisp_Screen", t, V(0, 2.15f, farZ-0.05f), V(4.0f, 1.9f, 0.06f), mScreen);
        // 상단 로고 바
        Cube("WallDisp_TopBar", t, V(0, 3.22f, farZ-0.04f), V(3.8f, 0.08f, 0.04f), mGrow);
    }

    // 연속 재배 선반 랙
    static void BuildRack(Transform parent, float backX, float rackLen, bool leftSide)
    {
        float sign   = leftSide ? 1f : -1f;
        float depth  = 0.65f;
        int   levels = 4;
        float lvlH   = 0.75f;
        float totalH = levels * lvlH;
        float baseY  = 0.05f;
        float rackZ  = 0.5f + rackLen * 0.5f;

        Cube($"RackBack_{backX}", parent,
            V(backX, baseY + totalH * 0.5f, rackZ),
            V(0.06f, totalH, rackLen), mShelf, col: true);

        Cube($"RackTopBar_{backX}", parent,
            V(backX + sign * depth * 0.5f, baseY + totalH, rackZ),
            V(depth, 0.05f, rackLen), mMetal);

        int pilCnt = 5;
        for (int p = 0; p <= pilCnt; p++)
        {
            float pz = 0.5f + p * (rackLen / pilCnt);
            Cube($"Pillar_{backX}_{p}", parent,
                V(backX + sign * depth * 0.5f, baseY + totalH * 0.5f, pz),
                V(0.06f, totalH, 0.06f), mMetal);
        }

        for (int lvl = 0; lvl < levels; lvl++)
        {
            float yBot = baseY + lvl * lvlH;

            Cube($"Board_{backX}_{lvl}", parent,
                V(backX + sign * depth * 0.5f, yBot + 0.02f, rackZ),
                V(depth, 0.04f, rackLen), mShelf, col: true);

            Cube($"LED_{backX}_{lvl}", parent,
                V(backX + sign * depth * 0.5f, yBot + lvlH - 0.06f, rackZ),
                V(depth - 0.06f, 0.04f, rackLen - 0.1f), mGrow);

            // 수경 재배 트레이
            Cube($"Tray_{backX}_{lvl}", parent,
                V(backX + sign * depth * 0.5f, yBot + 0.055f, rackZ),
                V(depth - 0.06f, 0.025f, rackLen - 0.15f), mDesk);

            int plantCnt = Mathf.FloorToInt(rackLen / 0.30f);
            float px = backX + sign * depth * 0.5f;
            for (int pi = 0; pi < plantCnt; pi++)
            {
                float pz    = 0.5f + pi * 0.30f + 0.15f;
                float pyBot = yBot + 0.06f;
                int   tp    = (pi + lvl) % 3;

                if (tp == 0) // 방울토마토
                {
                    float sh = 0.07f + (pi % 4) * 0.015f;
                    Cube($"FStem_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh * 0.5f, pz), V(0.022f, sh, 0.022f), mPlant);
                    int tCnt = 1 + pi % 3;
                    for (int fi = 0; fi < tCnt; fi++)
                    {
                        float fo = (fi - tCnt * 0.5f + 0.5f) * 0.054f;
                        Sphere($"Tom_{backX}_{lvl}_{pi}_{fi}", parent,
                            V(px + fo, pyBot + sh + 0.036f, pz + (fi % 2) * 0.038f),
                            0.032f + (pi % 3) * 0.006f, mFruitRed);
                    }
                    Cube($"TCalyx_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh + 0.035f, pz), V(0.046f, 0.010f, 0.046f), mCalyx);
                }
                else if (tp == 1) // 딸기
                {
                    float sh = 0.04f + (pi % 3) * 0.010f;
                    Cube($"FStem_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh * 0.5f, pz), V(0.016f, sh, 0.016f), mPlant);
                    float sr = 0.030f + (pi % 4) * 0.008f;
                    Sphere($"Berry_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh + sr, pz), sr, mFruitRed);
                    Cube($"BCalyxA_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh + sr * 1.7f, pz), V(0.050f, 0.009f, 0.016f), mCalyx);
                    Cube($"BCalyxB_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh + sr * 1.7f, pz), V(0.016f, 0.009f, 0.050f), mCalyx);
                }
                else // 귤 / 오렌지
                {
                    float sh = 0.045f + (pi % 4) * 0.012f;
                    Cube($"FStem_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh * 0.5f, pz), V(0.018f, sh, 0.018f), mPlant);
                    float cr = 0.040f + (pi % 3) * 0.010f;
                    Sphere($"Citrus_{backX}_{lvl}_{pi}", parent,
                        V(px, pyBot + sh + cr, pz), cr, mFruitOrg);
                    Cube($"CLeaf_{backX}_{lvl}_{pi}", parent,
                        V(px + 0.028f, pyBot + sh + cr * 0.75f, pz),
                        V(0.034f, 0.007f, 0.016f), mCalyx);
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // LIGHTS
    // ═══════════════════════════════════════════════════════════════
    static void BuildLights(Transform root)
    {
        var t = Child(root, "SmartFarm_Lights");

        // 컨트롤룸
        PL(t, "CR_1",   V(-3f, 3.6f, 2.5f), new Color(0.20f, 0.50f, 1.0f), 4.0f, 12f);
        PL(t, "CR_2",   V( 3f, 3.6f, 2.5f), new Color(0.20f, 0.50f, 1.0f), 4.0f, 12f);
        PL(t, "CR_3",   V(-3f, 3.6f, 7.5f), new Color(0.20f, 0.50f, 1.0f), 3.5f, 12f);
        PL(t, "CR_4",   V( 3f, 3.6f, 7.5f), new Color(0.20f, 0.50f, 1.0f), 3.5f, 12f);
        PL(t, "MonGlow",  V(-4.5f, 2.2f, 4.5f), new Color(0.0f, 0.5f, 1.0f), 3.5f, 7f);
        PL(t, "DeskGlow", V(-2.5f, 2.0f, 4.5f), new Color(0.3f, 0.6f, 1.0f), 2.5f, 6f);

        // 유리문 코리도어
        PL(t, "DoorGlow", V(0f, 3.2f, DIV_Z), new Color(0.4f, 0.7f, 1.0f), 2.5f, 5f);

        // 재배실 (PR_ 접두어 → ScenarioManager가 색상 변경)
        for (int i = 0; i < 6; i++)
        {
            float lz = DIV_Z + 1.5f + i * 2.0f;
            PL(t, $"PR_L_{i}", V(-4.5f, 2.5f, lz), new Color(0.45f, 0.65f, 1.0f), 4.0f, 6f);
            PL(t, $"PR_R_{i}", V( 4.5f, 2.5f, lz), new Color(0.45f, 0.65f, 1.0f), 4.0f, 6f);
        }
        PL(t, "PR_C1", V(0, 3.5f, DIV_Z + 4f), new Color(0.5f, 0.7f, 1.0f), 3f, 8f);
        PL(t, "PR_C2", V(0, 3.5f, DIV_Z + 9f), new Color(0.5f, 0.7f, 1.0f), 3f, 8f);

        // 선반 레벨별 LED 생장 조명 (각 선반 위에 실제 Light 추가)
        float[] sBackX = { -5.15f, 5.15f };
        float[] sSigns = { 1f, -1f };
        const float sDepth = 0.65f, sLvlH = 0.75f, sBaseY = 0.05f;
        float[] lzOff = { 2.5f, 6.0f, 9.5f };
        for (int si = 0; si < 2; si++)
        {
            float sx = sBackX[si] + sSigns[si] * sDepth * 0.5f;
            for (int lvl = 0; lvl < 4; lvl++)
            {
                float ly = sBaseY + lvl * sLvlH + sLvlH - 0.20f;
                for (int lp = 0; lp < lzOff.Length; lp++)
                    PL(t, $"PR_LED_{si}_{lvl}_{lp}",
                       V(sx, ly, DIV_Z + lzOff[lp]),
                       new Color(0.52f, 0.70f, 1.0f), 2.8f, 2.2f);
            }
        }
    }

    static Light PL(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var lt = go.AddComponent<Light>();
        lt.type      = LightType.Point;
        lt.color     = col;
        lt.intensity = intensity;
        lt.range     = range;
        lt.shadows   = LightShadows.None;
        return lt;
    }

    // ═══════════════════════════════════════════════════════════════
    // PLAYER  (CharacterController 크기 조정 → 문 안 닿음)
    // ═══════════════════════════════════════════════════════════════
    static void BuildPlayer(ref Camera cam)
    {
        var player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 0f, 3f);
        player.transform.rotation = Quaternion.identity;

        // CharacterController: height 1.7m, center (0, 0.85, 0)
        var cc = player.AddComponent<CharacterController>();
        cc.height     = 1.7f;
        cc.center     = new Vector3(0f, 0.85f, 0f);
        cc.radius     = 0.35f;
        cc.skinWidth  = 0.05f;

        player.AddComponent<PlayerController>();

        if (cam == null)
        {
            var cgo = new GameObject("Main Camera");
            cgo.tag = "MainCamera";
            cam = cgo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane  = 100f;
        }

        cam.transform.SetParent(player.transform);
        cam.transform.localPosition = new Vector3(0, 1.3f, 0);
        cam.transform.localRotation = Quaternion.identity;
    }

    // ═══════════════════════════════════════════════════════════════
    // GAME MANAGER  (SensorData + ScenarioManager + StatusBoard)
    // ═══════════════════════════════════════════════════════════════
    static void BuildGameManager()
    {
        var gm = new GameObject("GameManager");
        gm.AddComponent<SensorData>();
        gm.AddComponent<ScenarioManager>();
        gm.AddComponent<AgentFSM>();
        gm.AddComponent<GrowthEngine>();
        gm.AddComponent<VirtualDeviceManager>();
        gm.AddComponent<WorldDisplay>();
    }

    // 씬 재빌드 없이 AgentFSM만 추가
    [MenuItem("SmartFarm/Add AgentFSM (씬 유지)")]
    public static void AddAgentFSM()
    {
        var gm = GameObject.Find("GameManager");
        if (gm == null) { Debug.LogError("[SmartFarm] GameManager를 찾을 수 없습니다."); return; }
        if (gm.GetComponent<AgentFSM>() != null) { Debug.Log("[SmartFarm] AgentFSM이 이미 존재합니다."); return; }
        gm.AddComponent<AgentFSM>();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        Debug.Log("[SmartFarm] AgentFSM 추가 완료. 씬을 저장하세요.");
    }

    // 씬 재빌드 없이 GrowthEngine만 추가
    [MenuItem("SmartFarm/Add GrowthEngine (씬 유지)")]
    public static void AddGrowthEngine()
    {
        var gm = GameObject.Find("GameManager");
        if (gm == null) { Debug.LogError("[SmartFarm] GameManager를 찾을 수 없습니다."); return; }
        if (gm.GetComponent<GrowthEngine>() != null) { Debug.Log("[SmartFarm] GrowthEngine이 이미 존재합니다."); return; }
        gm.AddComponent<GrowthEngine>();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        Debug.Log("[SmartFarm] GrowthEngine 추가 완료. 씬을 저장하세요.");
    }

    // 씬 재빌드 없이 VirtualDeviceManager만 추가
    [MenuItem("SmartFarm/Add VirtualDevices (씬 유지)")]
    public static void AddVirtualDevices()
    {
        var gm = GameObject.Find("GameManager");
        if (gm == null) { Debug.LogError("[SmartFarm] GameManager를 찾을 수 없습니다."); return; }
        if (gm.GetComponent<VirtualDeviceManager>() != null)
        {
            Debug.Log("[SmartFarm] VirtualDeviceManager가 이미 존재합니다.");
            return;
        }
        gm.AddComponent<VirtualDeviceManager>();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        Debug.Log("[SmartFarm] VirtualDeviceManager 추가 완료. 씬을 저장하세요.");
    }

    // ═══════════════════════════════════════════════════════════════
    // CCTV  (재배실 CCTV 카메라 2대)
    // ═══════════════════════════════════════════════════════════════
    static void BuildCCTV(Transform root)
    {
        // CCTVCam1: 재배실 입구쪽 천장, 전체 부감 뷰
        var g1 = new GameObject("CCTVCam1");
        g1.transform.SetParent(root, false);
        g1.transform.position = new Vector3(0f, 3.7f, DIV_Z + 2.5f);
        g1.transform.rotation = Quaternion.Euler(42f, 180f, 0f);
        var c1 = g1.AddComponent<Camera>();
        c1.fieldOfView   = 72f;
        c1.nearClipPlane = 0.1f;
        c1.farClipPlane  = 25f;
        c1.clearFlags    = CameraClearFlags.SolidColor;
        c1.backgroundColor = new Color(0f, 0.02f, 0.06f);
        c1.enabled = false; // WorldDisplay가 활성화

        // CCTVCam2: 재배실 중간, 왼쪽 선반 측면 뷰
        var g2 = new GameObject("CCTVCam2");
        g2.transform.SetParent(root, false);
        g2.transform.position = new Vector3(0.5f, 2.2f, DIV_Z + 9f);
        g2.transform.rotation = Quaternion.Euler(12f, 90f, 0f);
        var c2 = g2.AddComponent<Camera>();
        c2.fieldOfView   = 60f;
        c2.nearClipPlane = 0.1f;
        c2.farClipPlane  = 18f;
        c2.clearFlags    = CameraClearFlags.SolidColor;
        c2.backgroundColor = new Color(0f, 0.02f, 0.06f);
        c2.enabled = false;
    }

    // ═══════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════
    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // col=true → BoxCollider 유지 (벽·바닥·주요 구조물)
    // col=false → BoxCollider 제거 (장식·LED·식물 등)
    static GameObject Cube(string name, Transform parent, Vector3 lp, Vector3 sc,
                           Material mat, bool col = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale    = sc;
        go.transform.localRotation = Quaternion.identity;
        if (mat != null)
            go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!col)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }
        return go;
    }

    static GameObject Sphere(string name, Transform parent, Vector3 lp, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale    = Vector3.one * radius * 2f;
        go.transform.localRotation = Quaternion.identity;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return go;
    }
}

// ────────────────────────────────────────────────────────────────────
[InitializeOnLoad]
static class SceneBuilderAutoRun
{
    const string MarkerPath = "Assets/.auto_build_scene";

    static SceneBuilderAutoRun()
    {
        if (!File.Exists(MarkerPath)) return;
        File.Delete(MarkerPath);
        EditorApplication.delayCall += SceneBuilder.BuildScene;
    }
}

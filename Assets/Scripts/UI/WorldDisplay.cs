using System;
using UnityEngine;
using UnityEngine.UI;
using SmartFarm.Sensor;
using SmartFarm.Core;

namespace SmartFarm.UI
{
    /// 3D 월드에 배치되는 현황판
    ///  관제실 TV (840×500 canvas  → 4.2×2.5m)
    ///  재배실 벽 디스플레이 (800×380 canvas → 4.0×1.9m)
    ///  재배실 콘솔 F키 패널 (440×360 canvas → 0.88×0.72m)
    ///  CCTV 세팅 (CCTVCam1/2 → SubPanelA/B RenderTexture)
    public class WorldDisplay : MonoBehaviour
    {
        // ── 관제실 TV ─────────────────────────────────────────────────
        Text   _crTemp, _crHum, _crLux, _crCo2;
        Image  _crBarT, _crBarH, _crBarL, _crBarC;
        Text   _crTime, _crLive;
        Text[] _crSysVal = new Text[6];
        Text[] _crLogTime, _crLogType, _crLogDesc;

        // ── 재배실 디스플레이 ──────────────────────────────────────────
        Text  _prTemp, _prHum, _prLux, _prCo2;
        Image _prBarT, _prBarH, _prBarL, _prBarC;
        Text  _prScen, _prLight, _prSpd, _prLive;
        Text  _prTS, _prHS, _prLS, _prCS;

        // ── 콘솔 F키 패널 ─────────────────────────────────────────────
        Text[] _fkActive = new Text[5];

        AgentFSM     _agent;
        GrowthEngine _growth;
        Font _font;
        float _blinkT;
        bool  _blink;

        // 캔버스 크기 (2× 해상도)
        const float CRW = 840f, CRH = 500f;
        const float PRW = 800f, PRH = 380f;
        const float FKW = 440f, FKH = 360f;

        // ── 팔레트 ────────────────────────────────────────────────────
        static Color BG   = new Color(0.03f, 0.06f, 0.12f);
        static Color BG2  = new Color(0.05f, 0.09f, 0.16f);
        static Color BG3  = new Color(0.02f, 0.04f, 0.09f);
        static Color CYN  = new Color(0f,    0.83f, 1f);
        static Color DIM  = new Color(0f,    0.40f, 0.60f, 0.6f);
        static Color GRN  = new Color(0.20f, 0.95f, 0.45f);
        static Color YEL  = new Color(1f,    0.88f, 0.20f);
        static Color RED  = new Color(1f,    0.25f, 0.08f);
        static Color ORG  = new Color(1f,    0.55f, 0.10f);
        static Color LBL  = new Color(0.45f, 0.75f, 1f);
        static Color GRA  = new Color(0.50f, 0.60f, 0.70f);
        static Color PUR  = new Color(0.40f, 0.40f, 1f);

        // ═════════════════════════════════════════════════════════════
        void Start()
        {
            _font  = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 14);
            _agent  = FindObjectOfType<AgentFSM>();
            _growth = FindObjectOfType<GrowthEngine>();

            BuildCR();
            BuildPR();
            BuildConsole();
            SetupCCTV();
        }

        void Update()
        {
            _blinkT += Time.unscaledDeltaTime;
            if (_blinkT > 0.5f) { _blinkT = 0; _blink = !_blink; }
            RefreshCR();
            RefreshPR();
            RefreshConsole();
        }

        // ═════════════════════════════════════════════════════════════
        // CCTV 카메라 → 오른쪽 벽 패널에 실시간 영상 출력
        // ═════════════════════════════════════════════════════════════
        void SetupCCTV()
        {
            SetupOneCam("CCTVCam1", "SubPanelA");
            SetupOneCam("CCTVCam2", "SubPanelB");
        }

        void SetupOneCam(string camName, string panelName)
        {
            var camGO = GameObject.Find(camName);
            var panel = GameObject.Find(panelName);
            if (camGO == null || panel == null) return;

            var cam = camGO.GetComponent<Camera>();
            if (cam == null) return;

            var rt = new RenderTexture(512, 288, 16, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;
            rt.Create();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0.02f, 0.06f);
            cam.enabled = true;

            var rend = panel.GetComponent<Renderer>();
            if (rend == null) return;

            // Resources 폴더의 material을 사용해 빌드에서 셰이더가 제거되지 않도록 보장
            var templateMat = Resources.Load<Material>("CCTV_Unlit");
            Material mat = templateMat != null
                ? new Material(templateMat)
                : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", rt);
            mat.SetColor("_BaseColor", Color.white);
            rend.material = mat;
        }

        // ═════════════════════════════════════════════════════════════
        // 관제실 TV 현황판 (840×500, 4.2×2.5m)
        // ═════════════════════════════════════════════════════════════
        void BuildCR()
        {
            var mon = GameObject.Find("MonScreen");
            if (mon == null) return;
            var mp = mon.transform.position;
            var ms = mon.transform.localScale; // (0.06, 2.5, 4.2)

            float faceX = mp.x + ms.x * 0.5f + 0.012f;
            var root = MakeCanvas("CR_Display",
                new Vector3(faceX, mp.y, mp.z),
                Quaternion.Euler(0, -90, 0),
                ms.z / CRW, ms.y / CRH, CRW, CRH);

            float W = CRW, H = CRH;
            Img(root, 0, 0, W, H, BG);
            Img(root, 0, H-6, W, 6, CYN);
            Img(root, 0, H-60, W, 60, BG2);
            Txt(root, 16, H-56, W*0.62f, 52, "  SMART FARM  CONTROL", 28, CYN, TextAnchor.MiddleLeft);
            _crTime = Txt(root, W*0.65f, H-52, W*0.20f, 44, "", 22, DIM, TextAnchor.MiddleRight);
            _crLive = Txt(root, W*0.86f, H-52, W*0.12f, 44, "● LIVE", 18, GRN, TextAnchor.MiddleCenter);
            Img(root, 4, H-62, W-8, 2, DIM);

            float by = 6, bh = H - 68;
            float lw = W*0.60f, rw = W - lw - 14, rx = lw + 12;
            float ah = bh * 0.50f, ay = by + bh - ah;

            // A. 환경 현황
            SecBox(root, 6, ay, lw-4, ah, "A.  ENVIRONMENTAL  STATUS");
            float gw = lw - 24, cw = gw * 0.5f - 4, ch = (ah-50)*0.5f - 4;
            float gx = 14;
            _crTemp = ECard(root, gx,      ay+44+ch+6, cw, ch, "TEMPERATURE","°C",  out _crBarT);
            _crHum  = ECard(root, gx+cw+8, ay+44+ch+6, cw, ch, "HUMIDITY",   "%",   out _crBarH);
            _crLux  = ECard(root, gx,      ay+44,       cw, ch, "ILLUMINANCE","lux", out _crBarL);
            _crCo2  = ECard(root, gx+cw+8, ay+44,       cw, ch, "CO2",        "ppm", out _crBarC);

            // B. 시스템 상태
            SecBox(root, rx, ay, rw, ah, "B.  SYSTEM");
            string[] sLbl = { "MODE","SCENARIO","SPEED","TEMP","HUM","LUX" };
            float sy = ay + ah - 68;  // 타이틀 아래 첫 행 bottom 위치
            for (int i = 0; i < sLbl.Length; i++)
            {
                float ry = sy - i * 28;
                Img(root, rx+4, ry, rw-8, 26, BG3);
                Img(root, rx+4, ry-2, rw-8, 2, new Color(0.08f,0.18f,0.3f));
                Txt(root, rx+10, ry, (rw-8)*0.48f, 26, sLbl[i], 14, DIM, TextAnchor.MiddleLeft);
                _crSysVal[i] = Txt(root, rx+10+(rw-8)*0.48f, ry, (rw-8)*0.50f, 26, "-", 14, LBL, TextAnchor.MiddleRight);
            }

            // C. 이벤트 로그
            SecBox(root, 6, by, lw-4, ah-4, "C.  AGENT LOG  &  EVENT");
            float ly = by+44, lh = ah - 4 - 50;
            float tw=80, ew=96, dw = lw-24-tw-ew;
            Img(root, 14, ly, lw-22, 28, new Color(0.07f,0.13f,0.22f));
            Txt(root, 18,       ly, tw, 28, "TIME",        16, CYN, TextAnchor.MiddleLeft);
            Txt(root, 18+tw,    ly, ew, 28, "EVENT",       16, CYN, TextAnchor.MiddleLeft);
            Txt(root, 18+tw+ew, ly, dw, 28, "DESCRIPTION", 16, CYN, TextAnchor.MiddleLeft);
            Img(root, 14, ly+28, lw-22, 2, DIM);
            float lry = ly + 32;
            int maxL = Mathf.FloorToInt(lh / 26f);
            _crLogTime = new Text[maxL]; _crLogType = new Text[maxL]; _crLogDesc = new Text[maxL];
            for (int i = 0; i < maxL; i++)
            {
                float r = lry + i * 26;
                if (i % 2 == 0) Img(root, 14, r, lw-22, 26, new Color(0.04f,0.08f,0.14f));
                _crLogTime[i] = Txt(root, 18,       r, tw, 26, "", 16, new Color(0.4f,0.7f,1f), TextAnchor.MiddleLeft);
                _crLogType[i] = Txt(root, 18+tw,    r, ew, 26, "", 14, CYN, TextAnchor.MiddleLeft);
                _crLogDesc[i] = Txt(root, 18+tw+ew, r, dw, 26, "", 14, new Color(0.8f,0.9f,1f), TextAnchor.MiddleLeft);
            }

            // D. 시나리오
            SecBox(root, rx, by, rw, ah-4, "D.  SCENARIO");
            string[] fk = { "F1","F2","F3","F4","F5" };
            string[] fl = { "폭염  38°C","가뭄  20%","야간  50lux","초기화","가속  x5" };
            Color[]  fc = { RED, ORG, PUR, GRN, YEL };
            float dy = by + (ah-4) - 74;  // 타이틀 아래 첫 행 bottom 위치
            for (int i = 0; i < 5; i++)
            {
                float fy = dy - i * 34;
                Img(root, rx+4, fy, rw-8, 32, BG3);
                Img(root, rx+6, fy+2, 34, 28, new Color(fc[i].r*.15f, fc[i].g*.15f, fc[i].b*.15f));
                Txt(root, rx+6, fy+2, 34, 28, fk[i], 14, fc[i], TextAnchor.MiddleCenter);
                Txt(root, rx+46, fy, rw-54, 32, fl[i], 16, new Color(0.75f,.85f,1f), TextAnchor.MiddleLeft);
            }
        }

        // ═════════════════════════════════════════════════════════════
        // 재배실 디스플레이 (800×380, 4.0×1.9m)
        // ═════════════════════════════════════════════════════════════
        void BuildPR()
        {
            var disp = GameObject.Find("WallDisp_Screen");
            if (disp == null) return;
            var dp = disp.transform.position;
            var ds = disp.transform.localScale; // (4.0, 1.9, 0.06)

            float faceZ = dp.z - ds.z * 0.5f - 0.012f;
            var root = MakeCanvas("PR_Display",
                new Vector3(dp.x, dp.y, faceZ),
                Quaternion.Euler(0, 0, 0),
                ds.x / PRW, ds.y / PRH, PRW, PRH);

            float W = PRW, H = PRH;
            Img(root, 0, 0, W, H, BG);
            Img(root, 0, H-6, W, 6, GRN);
            Img(root, 0, H-56, W, 56, BG2);
            Txt(root, 16, H-52, W*0.68f, 48, "  PLANT ROOM  MONITORING", 28, GRN, TextAnchor.MiddleLeft);
            Txt(root, W*0.68f, H-52, W*0.20f, 48, "", 20, DIM, TextAnchor.MiddleRight);
            _prLive = Txt(root, W*0.89f, H-52, W*0.09f, 48, "● LIVE", 16, GRN, TextAnchor.MiddleCenter);
            Img(root, 4, H-58, W-8, 2, DIM);

            float by = 6, bh = H - 64;
            float lw = W*0.54f-4, rw = W - lw - 10, rx = lw + 8;

            // 센서 그리드
            SecBox(root, 6, by, lw, bh, "SENSOR  DATA");
            float gw = lw - 20, cw = gw*0.5f-4, ch = (bh-50)*0.5f-4;
            float gx = 14;
            _prTemp = ECard(root, gx,      by+44+ch+6, cw, ch, "TEMP","°C",  out _prBarT);
            _prHum  = ECard(root, gx+cw+8, by+44+ch+6, cw, ch, "HUM", "%",   out _prBarH);
            _prLux  = ECard(root, gx,      by+44,       cw, ch, "LUX", "lux", out _prBarL);
            _prCo2  = ECard(root, gx+cw+8, by+44,       cw, ch, "CO2", "ppm", out _prBarC);

            // 생장 상태
            SecBox(root, rx, by, rw, bh, "GROW  STATUS");
            float sx = rx+6, sw = rw - 12;
            float scenY = by + bh - 50;
            Img(root, sx, scenY, sw, 40, BG3);
            _prScen = Txt(root, sx, scenY, sw, 40, "정상 운영", 22, YEL, TextAnchor.MiddleCenter);

            string[] gl = { "TEMP","HUM","LIGHT","CO2" };
            Text[] gv = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                float ry = scenY - (i+1)*34 - 2;
                Img(root, sx, ry, sw, 32, BG3);
                Img(root, sx, ry+32, sw, 2, new Color(0.08f,0.18f,0.3f));
                Txt(root, sx+6, ry, sw*0.40f, 32, gl[i], 16, DIM, TextAnchor.MiddleLeft);
                gv[i] = Txt(root, sx+sw*0.40f, ry, sw*0.58f, 32, "NORMAL", 16, GRN, TextAnchor.MiddleRight);
            }
            _prTS=gv[0]; _prHS=gv[1]; _prLS=gv[2]; _prCS=gv[3];

            float liY = scenY - 4*36 - 8;
            Img(root, sx, liY, sw, 4, DIM);
            liY -= 36;
            Img(root, sx, liY, sw, 32, BG3);
            _prLight = Txt(root, sx, liY, sw, 32, "GROW LIGHT  ●  ON", 16, GRN, TextAnchor.MiddleCenter);

            float spY = liY - 36;
            Img(root, sx, spY, sw, 32, BG3);
            _prSpd = Txt(root, sx, spY, sw, 32, "", 16, YEL, TextAnchor.MiddleCenter);

            // F키 힌트 (하단)
            string[] fk = { "F1","F2","F3","F4","F5" };
            Color[]  fc = { RED, ORG, PUR, GRN, YEL };
            float fW = sw / 5f;
            Img(root, sx, by+6, sw, 30, new Color(0.04f,0.08f,0.14f));
            for (int i = 0; i < 5; i++)
                Txt(root, sx+i*fW, by+6, fW, 30, fk[i], 16, fc[i], TextAnchor.MiddleCenter);
        }

        // ═════════════════════════════════════════════════════════════
        // 재배실 입구 콘솔 – F키 제어 패널 (440×360, 0.88×0.72m)
        // ═════════════════════════════════════════════════════════════
        void BuildConsole()
        {
            var scr = GameObject.Find("Console_Scr");
            if (scr == null) return;
            var sp = scr.transform.position;
            var ss = scr.transform.localScale; // (0.88, 0.72, 0.04)

            // 콘솔 스크린 면(+Z 방향, 플레이어 진입쪽)
            float faceZ = sp.z + ss.z * 0.5f + 0.008f;
            var root = MakeCanvas("CON_Display",
                new Vector3(sp.x, sp.y, faceZ),
                Quaternion.Euler(0, 180, 0),
                ss.x / FKW, ss.y / FKH, FKW, FKH);

            float W = FKW, H = FKH;
            Img(root, 0, 0, W, H, BG);
            Img(root, 0, H-4, W, 4, CYN);
            Img(root, 0, H-52, W, 52, BG2);
            Txt(root, 12, H-48, W-14, 44, "SCENARIO CONTROL", 22, CYN, TextAnchor.MiddleCenter);
            Img(root, 2, H-54, W-4, 2, DIM);

            string[] fk = { "F1","F2","F3","F4","F5" };
            string[] fl = { "폭염  38°C", "가뭄  20%", "야간  50lux", "초기화", "가속  x5" };
            string[] fd = { "고온 환경 시뮬레이션", "저습도 가뭄 환경", "야간 저조도 모드", "모든 값 기본 복구", "5배 시뮬레이션 속도" };
            Color[]  fc = { RED, ORG, PUR, GRN, YEL };

            float dy = H - 58, rh = (dy - 10) / 5f;
            _fkActive = new Text[5];
            for (int i = 0; i < 5; i++)
            {
                float fy = dy - (i+1)*rh + 4;
                Img(root, 6, fy, W-12, rh-6, BG3);
                Img(root, 8, fy+2, 54, rh-10, new Color(fc[i].r*.18f, fc[i].g*.18f, fc[i].b*.18f));
                Txt(root, 8, fy+2, 54, rh-10, fk[i], 20, fc[i], TextAnchor.MiddleCenter);
                Txt(root, 68, fy+2, W-80, (rh-10)*0.55f, fl[i], 20, new Color(0.85f,.92f,1f), TextAnchor.MiddleLeft);
                _fkActive[i] = Txt(root, 68, fy+2+(rh-10)*0.52f, W-80, (rh-10)*0.48f, fd[i], 14, GRA, TextAnchor.MiddleLeft);
            }
        }

        // ═════════════════════════════════════════════════════════════
        // 데이터 갱신
        // ═════════════════════════════════════════════════════════════
        void RefreshCR()
        {
            var d = SensorData.Instance;
            if (d == null || _crTemp == null) return;

            _crTime.text = DateTime.Now.ToString("HH:mm:ss");
            _crLive.color = _blink ? GRN : new Color(0.1f,0.5f,0.2f);

            float t = d.Temperature, h = d.Humidity, l = d.Illuminance, c = d.CO2;
            // 색상은 BaseTemp/BaseHum(노이즈 없음)으로 판단 → AI 복구 완료 즉시 정상색 표시
            float bt = d.BaseTemp, bh = d.BaseHum;
            Set(_crTemp, $"{t:F1}", TC(bt)); Set(_crHum,  $"{h:F1}", HC(bh));
            Set(_crLux,  $"{l:F0}", LC(l));  Set(_crCo2,  $"{c:F0}", CC(c));
            Bar(_crBarT, t/50f,    TC(bt)); Bar(_crBarH,  h/100f,   HC(bh));
            Bar(_crBarL, l/1200f,  LC(l));  Bar(_crBarC,  c/1500f,  CC(c));

            string agentStr; Color agentCol;
            if (_agent == null) { agentStr = "AUTONOMOUS"; agentCol = CYN; }
            else if (_agent.State == AgentState.Idle)      { agentStr = "MONITORING";    agentCol = GRN; }
            else if (_agent.State == AgentState.Analyzing) { agentStr = "ANALYZING...";  agentCol = YEL; }
            else                                            { agentStr = _agent.ActionDesc; agentCol = ORG; }

            string[] sv = { agentStr, d.ActiveScenario, $"x{d.TimeAcceleration:F0}", TS(bt), HS(bh), LS(l) };
            Color[]  sc = { agentCol, SC(d.ActiveScenario), d.TimeAcceleration>1?YEL:GRN, TC(bt), HC(bh), LC(l) };
            for (int i=0; i<_crSysVal.Length; i++) Set(_crSysVal[i], sv[i], sc[i]);

            var log = d.EventLog;
            for (int i=0; i<_crLogTime.Length; i++)
            {
                if (i < log.Count) {
                    _crLogTime[i].text = log[i].Time;
                    Set(_crLogType[i], log[i].Type, EC(log[i].Type));
                    _crLogDesc[i].text = log[i].Desc;
                } else { _crLogTime[i].text = _crLogType[i].text = _crLogDesc[i].text = ""; }
            }
        }

        void RefreshPR()
        {
            var d = SensorData.Instance;
            if (d == null || _prTemp == null) return;

            _prLive.color = _blink ? GRN : new Color(0.1f,0.5f,0.2f);

            float t = d.Temperature, h = d.Humidity, l = d.Illuminance, c = d.CO2;
            float bt = d.BaseTemp, bh = d.BaseHum;
            Set(_prTemp, $"{t:F1}", TC(bt)); Set(_prHum,  $"{h:F1}", HC(bh));
            Set(_prLux,  $"{l:F0}", LC(l));  Set(_prCo2,  $"{c:F0}", CC(c));
            Bar(_prBarT, t/50f,   TC(bt)); Bar(_prBarH, h/100f,  HC(bh));
            Bar(_prBarL, l/1200f, LC(l));  Bar(_prBarC, c/1500f, CC(c));

            Set(_prScen, d.ActiveScenario, SC(d.ActiveScenario));
            Set(_prTS, TS(bt), TC(bt)); Set(_prHS, HS(bh), HC(bh));
            Set(_prLS, LS(l),  LC(l));  Set(_prCS, CS(c),  CC(c));

            string ll = l>400f?"GROW LIGHT  ●  ON":l>100f?"GROW LIGHT  ◐  DIM":"GROW LIGHT  ○  OFF";
            Color  lc = l>400f?GRN:l>100f?YEL:new Color(0.35f,.35f,.65f);
            Set(_prLight, ll, lc);
            if (_growth != null)
            {
                float gr = _growth.GrowthRate  * 100f;
                float tp = _growth.TotalGrowth * 100f;
                string speedPfx = d.TimeAcceleration > 1f ? $"SPEED x{d.TimeAcceleration:F0}  |  " : "";
                _prSpd.text  = $"{speedPfx}성장률 {gr:F0}%  |  진행 {tp:F0}%";
                _prSpd.color = gr > 70f ? GRN : gr > 30f ? YEL : ORG;
            }
            else
            {
                _prSpd.text = d.TimeAcceleration > 1f ? $"SPEED  x{d.TimeAcceleration:F0}" : "";
            }
        }

        void RefreshConsole()
        {
            var d = SensorData.Instance;
            if (d == null || _fkActive == null) return;

            string[] tags = { "폭염","가뭄","야간","정상","가속" };
            Color[]  fc   = { RED, ORG, PUR, GRN, YEL };
            for (int i = 0; i < 5 && i < _fkActive.Length; i++)
            {
                bool on = d.ActiveScenario.Contains(tags[i]);
                _fkActive[i].color = on ? fc[i] : GRA;
                // 부모 배경 색도 바꿀 수 있지만 간단히 텍스트 색으로만 표시
            }
        }

        // ═════════════════════════════════════════════════════════════
        // 색상 / 상태
        // ═════════════════════════════════════════════════════════════
        // BaseTemp/BaseHum 기반 색상 함수 (노이즈 없는 기준값 사용 → AI 복구 시 즉시 정상색)
        // TC: BaseTemp 28°C에서 ±2° 노이즈가 있어도 LBL(정상)로 안정 표시되도록 29 버퍼
        Color TC(float v) => v>=35f?RED :v>=29f?ORG :LBL;
        Color HC(float v) => v<=28f?ORG :v<=48f?YEL :LBL;
        Color LC(float v) => v<=100f?PUR:v>=800f?YEL:GRN;
        Color CC(float v) => v>=800f?RED:v>=600f?ORG:GRN;
        Color SC(string s){ if(s.Contains("폭염"))return RED; if(s.Contains("가뭄"))return ORG; if(s.Contains("야간"))return PUR; if(s.Contains("가속"))return YEL; return GRN; }
        Color EC(string s){ if(s.Contains("HEAT"))return RED; if(s.Contains("DRY"))return ORG; if(s.Contains("NIGHT"))return PUR; if(s.Contains("RESET"))return GRN; if(s.Contains("SPD"))return YEL; return CYN; }
        string TS(float v) => v>=35f?"CRITICAL":v>=29f?"WARNING":"NORMAL";
        string HS(float v) => v<=28f?"CRITICAL":v<=48f?"LOW"    :"NORMAL";
        string LS(float v) => v<=100f?"DARK"   :v>=900f?"BRIGHT" :"NORMAL";
        string CS(float v) => v>=800f?"HIGH"   :v>=600f?"ELEVATED":"NORMAL";

        static void Set(Text t, string s, Color c) { if(t){t.text=s; t.color=c;} }

        // ═════════════════════════════════════════════════════════════
        // UI 빌더 헬퍼
        // ═════════════════════════════════════════════════════════════
        GameObject MakeCanvas(string name, Vector3 pos, Quaternion rot,
                              float sx, float sy, float cw, float ch)
        {
            var go = new GameObject(name);
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.transform.position   = pos;
            go.transform.rotation   = rot;
            go.transform.localScale = new Vector3(sx, sy, sx);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(cw, ch);
            return go;
        }

        // x,y = 캔버스 좌하단 기준 (Y=0 = 하단)
        Image Img(GameObject p, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject("I");
            go.transform.SetParent(p.transform, false);
            var img = go.AddComponent<Image>();
            img.color = c;
            RT(go, x, y, w, h, p);
            return img;
        }

        Text Txt(GameObject p, float x, float y, float w, float h,
                 string text, int fs, Color c, TextAnchor align)
        {
            var s = text.Length > 0 ? text.Substring(0,Mathf.Min(6,text.Length)) : "t";
            var go = new GameObject(s);
            go.transform.SetParent(p.transform, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = fs; t.color = c;
            t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow   = VerticalWrapMode.Overflow;
            RT(go, x, y, w, h, p);
            return t;
        }

        void RT(GameObject go, float x, float y, float w, float h, GameObject parent)
        {
            float pw, ph;
            var prt = parent.GetComponent<RectTransform>();
            if (prt != null) { pw = prt.sizeDelta.x; ph = prt.sizeDelta.y; }
            else { pw = CRW; ph = CRH; }
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x - pw*0.5f, y - ph*0.5f);
            rt.sizeDelta = new Vector2(w, h);
        }

        void SecBox(GameObject p, float x, float y, float w, float h, string title)
        {
            Img(p, x,   y,   w,   h,   BG2);
            Img(p, x,   y+h-1, w, 1,   DIM);
            Img(p, x,   y,   w,   1,   DIM);
            Img(p, x,   y,   1,   h,   DIM);
            Img(p, x+w-1, y, 1,   h,   DIM);
            Img(p, x+1, y+h-40, 5, 38, CYN);
            Txt(p, x+12, y+h-38, w-14, 34, title, 16, DIM, TextAnchor.MiddleLeft);
            Img(p, x+1, y+h-42, w-2, 2,   DIM);
        }

        Text ECard(GameObject p, float x, float y, float w, float h,
                   string lbl, string unit, out Image bar)
        {
            Img(p, x,     y,   w, h, BG3);
            Img(p, x,     y+h-1, w, 1, DIM);
            Img(p, x,     y,   w, 1, DIM);
            Img(p, x,     y,   1, h, DIM);
            Img(p, x+w-1, y,   1, h, DIM);
            Txt(p, x+6,   y+h-18, w-8, 16, lbl, 13, GRA, TextAnchor.UpperLeft);
            Img(p, x+6, y+4, w-12, 8, BG2);
            bar = Img(p, x+6, y+4, 2, 8, GRN);
            bar.gameObject.name = $"Bar_{w-12:F1}";
            int valFs = Mathf.Clamp(Mathf.FloorToInt((h - 34f) * 0.65f), 18, 40);
            var val = Txt(p, x+4, y+14, w-40, h-34, "---", valFs, Color.white, TextAnchor.MiddleRight);
            Txt(p, x+w-38, y+14, 34, 20, unit, 13, LBL, TextAnchor.LowerRight);
            return val;
        }

        void Bar(Image bar, float ratio, Color col)
        {
            if (bar == null) return;
            float maxW = 100f;
            var n = bar.gameObject.name;
            if (n.StartsWith("Bar_")) float.TryParse(n.Substring(4), out maxW);
            bar.GetComponent<RectTransform>().sizeDelta =
                new Vector2(Mathf.Max(2f, Mathf.Clamp01(ratio)*maxW), 8f);
            bar.color = col;
        }
    }
}

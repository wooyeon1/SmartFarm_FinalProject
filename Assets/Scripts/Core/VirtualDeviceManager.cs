using System.Collections.Generic;
using UnityEngine;
using SmartFarm.Sensor;

namespace SmartFarm.Core
{
    /// 가상 제어 장치 시각화
    ///  냉각 팬  : 온도 > 28°C  → 4날개 알루미늄 천장 팬 회전 + 파란 발광
    ///  환기 팬  : 습도 > 80% 또는 CO2 > 650ppm → 벽면 팬 회전 + 초록 발광
    ///  스프링클러: 습도 < 50%  → 노즐 발광 + 물방울 낙하 시뮬레이션
    ///  LED 조광 : 조도값 비례로 선반 LED 발광 강도 자동 변화
    public class VirtualDeviceManager : MonoBehaviour
    {
        const float T_MAX    = 28f;
        const float H_MIN    = 50f,  H_MAX = 80f;
        const float C_MAX    = 650f;
        const float COOL_RPM = 480f;
        const float VENT_RPM = 360f;
        const float ACCEL    = 350f;  // 200 → 350: 팬 가속·감속 빠르게

        // 물방울 풀
        const int   POOL     = 80;
        const float GRAVITY  = -7f;
        const float INTERVAL = 0.055f;  // spawn 간격 (초당 ~18개)
        // 분사 수평 속도 범위 – 중심에서 4~5m 거리 작물에 닿도록 설정
        const float SPR_SPD_MIN = 2.8f;
        const float SPR_SPD_MAX = 4.8f;

        // ── 재질 ─────────────────────────────────────────────────────
        Material _mMetal, _mAlumCool, _mAlumVent, _mNozzle, _mWater;

        // ── 팬 로터 ───────────────────────────────────────────────────
        readonly List<Transform> _cRot = new List<Transform>();
        readonly List<Transform> _vRot = new List<Transform>();

        // ── 물방울 ────────────────────────────────────────────────────
        struct Drop { public Transform t; public Vector3 v; public bool on; }
        Drop[] _drops;
        readonly List<Vector3> _sprHeads = new List<Vector3>(); // 노즐 헤드 중심 (월드)
        float _spawnT;
        int   _di;
        float _pulse;

        // ── LED & 씬 조명 ─────────────────────────────────────────────
        Material _mLed;
        static readonly Color LED_BASE = new Color(0.55f, 0.72f, 1.0f) * 5f;

        // PR_ 점조명 (ScenarioManager 와 동일한 색상 세트)
        Light[] _prLights;
        static readonly Color LT_NORMAL  = new Color(0.45f, 0.65f, 1.00f);
        static readonly Color LT_HEAT    = new Color(1.00f, 0.22f, 0.05f);
        static readonly Color LT_DROUGHT = new Color(0.80f, 0.45f, 0.10f);
        static readonly Color LT_NIGHT   = new Color(0.05f, 0.05f, 0.20f);
        static readonly Color AMB_NORMAL  = new Color(0.010f, 0.020f, 0.040f);
        static readonly Color AMB_HEAT    = new Color(0.080f, 0.020f, 0.010f);
        static readonly Color AMB_DROUGHT = new Color(0.060f, 0.040f, 0.010f);
        static readonly Color AMB_NIGHT   = new Color(0.005f, 0.005f, 0.020f);

        // ── 팬 상태 ───────────────────────────────────────────────────
        float _cRpm, _vRpm;

        // ═════════════════════════════════════════════════════════════
        void Start()
        {
            MakeMats();
            InitPool();
            SpawnAll();
            HookLEDs();

            // PR_ 조명 캐싱
            var lightsRoot = GameObject.Find("SmartFarm_Lights");
            if (lightsRoot) _prLights = lightsRoot.GetComponentsInChildren<Light>();
        }

        void Update()
        {
            var d = SensorData.Instance;
            if (d == null) return;
            TickFans(d);
            TickSprinkler(d);
            TickDrops(d);
            TickLED(d);
        }

        // ═════════════════════════════════════════════════════════════
        // 재질 생성
        // ═════════════════════════════════════════════════════════════
        void MakeMats()
        {
            _mMetal    = Lit(new Color(0.08f, 0.10f, 0.13f), 0.85f, 0.9f);
            _mMetal.name = "Dev_Metal";

            // 냉각 팬 날개: 브러시드 알루미늄 (은빛)
            _mAlumCool = Lit(new Color(0.72f, 0.76f, 0.82f), 0.92f, 0.95f);
            _mAlumCool.name = "Dev_AlumCool";
            _mAlumCool.EnableKeyword("_EMISSION");
            _mAlumCool.SetColor("_EmissionColor", Color.black);

            // 환기 팬 날개: 약간 따뜻한 알루미늄
            _mAlumVent = Lit(new Color(0.70f, 0.75f, 0.72f), 0.88f, 0.93f);
            _mAlumVent.name = "Dev_AlumVent";
            _mAlumVent.EnableKeyword("_EMISSION");
            _mAlumVent.SetColor("_EmissionColor", Color.black);

            // 스프링클러 노즐
            _mNozzle   = Lit(new Color(0.08f, 0.10f, 0.14f), 0.50f, 0.1f);
            _mNozzle.name = "Dev_Nozzle";
            _mNozzle.EnableKeyword("_EMISSION");
            _mNozzle.SetColor("_EmissionColor", Color.black);

            // 물방울: 밝은 파랑 + 발광
            _mWater    = Lit(new Color(0.15f, 0.55f, 1.0f), 0.95f, 0f);
            _mWater.name = "Dev_Water";
            _mWater.EnableKeyword("_EMISSION");
            _mWater.SetColor("_EmissionColor", new Color(0f, 0.6f, 1.0f) * 2.5f);
        }

        // ═════════════════════════════════════════════════════════════
        // 물방울 풀 초기화
        // ═════════════════════════════════════════════════════════════
        void InitPool()
        {
            _drops = new Drop[POOL];
            for (int i = 0; i < POOL; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "WaterDrop";
                go.transform.localScale = new Vector3(0.018f, 0.030f, 0.018f);
                go.GetComponent<Renderer>().sharedMaterial = _mWater;
                Destroy(go.GetComponent<Collider>());
                go.SetActive(false);
                _drops[i] = new Drop { t = go.transform, v = Vector3.zero, on = false };
            }
        }

        // ═════════════════════════════════════════════════════════════
        // 장치 배치  재배실 Z[11~24]  X[-6~6]  Y[0~4]
        // ═════════════════════════════════════════════════════════════
        void SpawnAll()
        {
            // 냉각 팬: 좌·우 랙 위
            float[] cz = { 13.5f, 17.5f, 21.0f };
            foreach (float z in cz)
            {
                _cRot.Add(CeilFan(new Vector3(-4.5f, 3.80f, z)));
                _cRot.Add(CeilFan(new Vector3( 4.5f, 3.80f, z)));
            }

            // 환기 팬: 좌·우 벽
            float[] vz = { 15.0f, 20.5f };
            foreach (float z in vz)
            {
                _vRot.Add(WallVent(new Vector3(-5.90f, 2.2f, z)));
                _vRot.Add(WallVent(new Vector3( 5.90f, 2.2f, z)));
            }

            // 스프링클러: 중앙 천장
            float[] sz = { 13.0f, 15.5f, 18.0f, 20.5f };
            foreach (float z in sz)
                Sprinkler(new Vector3(0f, 3.92f, z));
        }

        // ─────────────────────────────────────────────────────────────
        // 천장 냉각 팬  pos = 팬 중심 월드 좌표 (Y=천장 아래)
        //  구조: 캐노피 → 다운로드 → 모터 하우징 + 4날개(90°간격)
        // ─────────────────────────────────────────────────────────────
        Transform CeilFan(Vector3 pos)
        {
            var root = new GameObject("CoolFan");
            root.transform.position = pos;

            // 천장 마운트 플레이트
            PL(CYL, "Canopy",  root, V(0, 0.018f,  0), V(0.13f, 0.014f, 0.13f), _mMetal);
            // 다운 로드
            PL(CYL, "DownRod", root, V(0, -0.105f, 0), V(0.020f, 0.095f, 0.020f), _mMetal);

            // 로터 (Y축 회전의 대상)
            var rotor = MkGO("Rotor", root, V(0, -0.22f, 0));

            // 모터 하우징 3단 구성
            PL(CYL, "MBody",  rotor, V(0,  0,      0), V(0.15f, 0.048f, 0.15f), _mMetal);
            PL(CYL, "MCapT",  rotor, V(0,  0.065f, 0), V(0.11f, 0.020f, 0.11f), _mMetal);
            PL(CYL, "MCapB",  rotor, V(0, -0.065f, 0), V(0.09f, 0.018f, 0.09f), _mMetal);

            // 날개 4장
            for (int i = 0; i < 4; i++)
            {
                var piv = MkGO($"BP{i}", rotor, Vector3.zero);
                piv.transform.localRotation = Quaternion.Euler(0, i * 90f, 0);

                // 연결 암 (허브 → 날개 이음)
                PL(CUB, $"Arm{i}", piv, V(0.06f, -0.005f, 0), V(0.08f, 0.022f, 0.022f), _mMetal);

                // 날개 본체 – 브러시드 알루미늄
                //   중심 X=0.325(허브에서 32.5cm)  폭 44cm  코드 13.5cm  두께 5.5mm
                var bl = PL(CUB, $"Bl{i}", piv, V(0.325f, 0f, 0f), V(0.44f, 0.0055f, 0.135f), _mAlumCool);
                // 피치 -10°: 회전 시 공기가 아래로
                bl.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            }

            return rotor.transform;
        }

        // ─────────────────────────────────────────────────────────────
        // 벽면 환기 팬  (YZ 평면 배치, X축 회전)
        // ─────────────────────────────────────────────────────────────
        Transform WallVent(Vector3 pos)
        {
            var root = new GameObject("WallVent");
            root.transform.position = pos;

            // 외부 프레임 4변
            PL(CUB, "FrT", root, V(0,  0.105f, 0), V(0.038f, 0.012f, 0.22f),  _mMetal);
            PL(CUB, "FrB", root, V(0, -0.105f, 0), V(0.038f, 0.012f, 0.22f),  _mMetal);
            PL(CUB, "FrL", root, V(0, 0, -0.105f), V(0.038f, 0.22f,  0.012f), _mMetal);
            PL(CUB, "FrR", root, V(0, 0,  0.105f), V(0.038f, 0.22f,  0.012f), _mMetal);
            // 그릴 가로 바 3개
            for (int g = 0; g < 3; g++)
                PL(CUB, $"Gr{g}", root, V(0, -0.06f + g * 0.06f, 0), V(0.025f, 0.007f, 0.192f), _mMetal);

            // 로터 (X축 회전)
            var rotor = MkGO("Rotor", root, Vector3.zero);

            // 허브 (납작한 정사각형)
            PL(CUB, "Hub", rotor, Vector3.zero, V(0.025f, 0.058f, 0.058f), _mMetal);

            // 날개 4장 (X축 90° 간격)
            for (int i = 0; i < 4; i++)
            {
                var piv = MkGO($"VP{i}", rotor, Vector3.zero);
                piv.transform.localRotation = Quaternion.Euler(i * 90f, 0, 0);
                // 날개: Y방향으로 뻗음, 두께는 X, 코드는 Z
                var bl = PL(CUB, $"VBl{i}", piv, V(0, 0.045f, 0), V(0.007f, 0.09f, 0.030f), _mAlumVent);
                bl.transform.localRotation = Quaternion.Euler(0, 0, -8f); // 피치
            }

            return rotor.transform;
        }

        // ─────────────────────────────────────────────────────────────
        // 스프링클러  pos = 천장 고정점
        // ─────────────────────────────────────────────────────────────
        void Sprinkler(Vector3 pos)
        {
            var root = new GameObject("Sprinkler");
            root.transform.position = pos;

            PL(CUB, "Pipe", root, V(0, -0.045f, 0), V(0.022f, 0.090f, 0.022f), _mMetal);
            PL(SPH, "Head", root, V(0, -0.110f, 0), V(0.058f, 0.042f, 0.058f), _mNozzle);

            // 분사 팁 4방향 (시각적 장식)
            for (int i = 0; i < 4; i++)
            {
                float rad = i * 90f * Mathf.Deg2Rad;
                PL(CUB, $"Tip{i}", root, V(Mathf.Sin(rad) * 0.04f, -0.132f, Mathf.Cos(rad) * 0.04f),
                   V(0.012f, 0.012f, 0.024f), _mNozzle);
            }

            // 헤드 중심을 분사 원점으로 등록
            _sprHeads.Add(pos + V(0, -0.115f, 0));
        }

        // ─────────────────────────────────────────────────────────────
        // 선반 LED 연결
        // ─────────────────────────────────────────────────────────────
        void HookLEDs()
        {
            var room = GameObject.Find("Room2_PlantRoom");
            if (room == null) return;

            Renderer sample = null;
            foreach (Transform tr in room.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name.StartsWith("LED_") || tr.name == "WalkwayCeil")
                {
                    sample = tr.GetComponent<Renderer>();
                    if (sample != null) break;
                }
            }
            if (sample == null) return;

            _mLed = new Material(sample.sharedMaterial);
            _mLed.name = "Dev_LED";
            foreach (Transform tr in room.GetComponentsInChildren<Transform>(true))
            {
                if (!tr.name.StartsWith("LED_") && tr.name != "WalkwayCeil") continue;
                var r = tr.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = _mLed;
            }
        }

        // ═════════════════════════════════════════════════════════════
        // Update 로직
        // ═════════════════════════════════════════════════════════════
        void TickFans(SensorData d)
        {
            float dt = Time.unscaledDeltaTime;

            // BaseTemp/BaseHum 기반 제어 (0.5초 노이즈 없이 안정적)
            // 냉각 팬: 초과 온도 비례 속도 (T_MAX+8°C 이상에서 최대)
            float coolExcess = Mathf.Max(0f, d.BaseTemp - T_MAX);
            float tc = Mathf.Clamp01(coolExcess / 8f) * COOL_RPM;

            // 환기 팬: 습도·CO2 초과량 비례 (정규화)
            float humEx = Mathf.Max(0f, d.BaseHum  - H_MAX) / 20f;
            float co2Ex = Mathf.Max(0f, d.BaseCO2  - C_MAX) / 100f;
            float tv    = Mathf.Clamp01(Mathf.Max(humEx, co2Ex)) * VENT_RPM;

            // 부드럽게 목표 속도로 수렴 (조건 해소 시 자연스럽게 감속 → 정지)
            _cRpm = Mathf.MoveTowards(_cRpm, tc, ACCEL * dt);
            _vRpm = Mathf.MoveTowards(_vRpm, tv, ACCEL * dt);

            foreach (var r in _cRot) if (r) r.Rotate(0, _cRpm * dt, 0);
            foreach (var r in _vRot) if (r) r.Rotate(_vRpm * dt, 0, 0);

            _mAlumCool.SetColor("_EmissionColor", new Color(0.3f, 0.6f, 1.0f) * (_cRpm / COOL_RPM * 1.2f));
            _mAlumVent.SetColor("_EmissionColor", new Color(0.2f, 1.0f, 0.4f) * (_vRpm / VENT_RPM));
        }

        void TickSprinkler(SensorData d)
        {
            // BaseHum 기반으로 안정적인 ON/OFF
            bool active = d.BaseHum < H_MIN;
            _pulse += Time.unscaledDeltaTime * (active ? 4.5f : 1.5f);
            // 활성: 발광 펄스 / 비활성: 부드럽게 꺼짐
            float target = active ? (0.55f + 0.45f * Mathf.Sin(_pulse)) * 6f : 0f;
            float cur = _mNozzle.GetColor("_EmissionColor").r * 6f / 0.7f; // 근사 현재값
            float glow = Mathf.MoveTowards(cur, target, Time.unscaledDeltaTime * 8f);
            _mNozzle.SetColor("_EmissionColor", new Color(0f, 0.7f, 1.0f) * glow);
        }

        void TickDrops(SensorData d)
        {
            float dt = Time.unscaledDeltaTime;

            // 활성 물방울 이동 (포물선)
            for (int i = 0; i < POOL; i++)
            {
                if (!_drops[i].on) continue;
                _drops[i].v.y += GRAVITY * dt;
                _drops[i].t.position += _drops[i].v * dt;
                if (_drops[i].t.position.y < 0.05f)
                {
                    _drops[i].on = false;
                    _drops[i].t.gameObject.SetActive(false);
                }
            }

            // BaseHum 기반 판단: 비활성 시 새 분사 중단 (기존 물방울은 낙하 완료까지 유지)
            if (d.BaseHum >= H_MIN || _sprHeads.Count == 0) return;

            _spawnT -= dt;
            if (_spawnT > 0f) return;
            _spawnT = INTERVAL;

            // 빈 슬롯에 360° 방사형 분사
            for (int k = 0; k < POOL; k++)
            {
                _di = (_di + 1) % POOL;
                if (_drops[_di].on) continue;

                // 무작위 수평 방위각
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float speed = Random.Range(SPR_SPD_MIN, SPR_SPD_MAX);

                var origin = _sprHeads[Random.Range(0, _sprHeads.Count)];
                _drops[_di].t.position = origin;
                _drops[_di].v = new Vector3(
                    Mathf.Sin(angle) * speed,   // 수평 방사
                    Random.Range(0.4f, 1.4f),   // 살짝 위 → 포물선 궤도로 멀리 도달
                    Mathf.Cos(angle) * speed);
                _drops[_di].on = true;
                _drops[_di].t.gameObject.SetActive(true);
                break;
            }
        }

        void TickLED(SensorData d)
        {
            // 선반 LED 발광 재질 (조도 비례)
            if (_mLed != null)
            {
                float r = Mathf.Clamp(d.Illuminance / 500f, 0.2f, 2.0f);
                _mLed.SetColor("_EmissionColor", LED_BASE * r);
            }

            // PR_ 점조명 & 앰비언트: Base값 초과량 비례 그라디언트
            // BaseTemp 보정 진행에 따라 조명이 단계적이 아닌 부드럽게 함께 변화
            float heatR  = Mathf.Clamp01((d.BaseTemp - T_MAX)  / 8f);   // 28→36°C 구간
            float drgtR  = Mathf.Clamp01((H_MIN - d.BaseHum)   / 20f);  // 50→30% 구간
            float nightR = Mathf.Clamp01((200f  - d.BaseLux)   / 150f); // 200→50lux 구간

            Color ltTarget; float ltIntensity; Color ambTarget;
            if (heatR > 0f)
            {
                ltTarget    = Color.Lerp(LT_NORMAL,   LT_HEAT,    heatR);
                ltIntensity = Mathf.Lerp(4.0f, 6.5f, heatR);
                ambTarget   = Color.Lerp(AMB_NORMAL,  AMB_HEAT,   heatR);
            }
            else if (drgtR > 0f)
            {
                ltTarget    = Color.Lerp(LT_NORMAL,   LT_DROUGHT, drgtR);
                ltIntensity = Mathf.Lerp(4.0f, 5.0f, drgtR);
                ambTarget   = Color.Lerp(AMB_NORMAL,  AMB_DROUGHT,drgtR);
            }
            else if (nightR > 0f)
            {
                ltTarget    = Color.Lerp(LT_NORMAL,   LT_NIGHT,   nightR);
                ltIntensity = Mathf.Lerp(4.0f, 0.7f, nightR);
                ambTarget   = Color.Lerp(AMB_NORMAL,  AMB_NIGHT,  nightR);
            }
            else
            {
                ltTarget = LT_NORMAL; ltIntensity = 4.0f; ambTarget = AMB_NORMAL;
            }

            float s = Time.unscaledDeltaTime * 2.0f;

            if (_prLights != null)
                foreach (var lt in _prLights)
                {
                    if (lt == null || !lt.name.StartsWith("PR_")) continue;
                    lt.color     = Color.Lerp(lt.color,     ltTarget,    s);
                    lt.intensity = Mathf.Lerp(lt.intensity, ltIntensity, s);
                }

            RenderSettings.ambientLight = Color.Lerp(
                RenderSettings.ambientLight, ambTarget, s * 0.6f);
        }

        // ═════════════════════════════════════════════════════════════
        // 헬퍼
        // ═════════════════════════════════════════════════════════════

        // 로컬 좌표 기준 프리미티브 생성
        static GameObject PL(PrimitiveType tp, string n, Transform par, Vector3 lp, Vector3 ls, Material m)
        {
            var go = GameObject.CreatePrimitive(tp);
            go.name = n;
            go.transform.SetParent(par, false);
            go.transform.localPosition = lp;
            go.transform.localScale    = ls;
            if (m) go.GetComponent<Renderer>().sharedMaterial = m;
            var c = go.GetComponent<Collider>();
            if (c) Destroy(c);
            return go;
        }

        static GameObject PL(PrimitiveType tp, string n, GameObject par, Vector3 lp, Vector3 ls, Material m)
            => PL(tp, n, par.transform, lp, ls, m);

        // 빈 GameObject 로컬 위치 생성
        static GameObject MkGO(string n, Transform par, Vector3 lp)
        {
            var go = new GameObject(n);
            go.transform.SetParent(par, false);
            go.transform.localPosition = lp;
            return go;
        }

        static GameObject MkGO(string n, GameObject par, Vector3 lp)
            => MkGO(n, par.transform, lp);

        static Material Lit(Color c, float sm, float mt)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", sm);
            m.SetFloat("_Metallic",   mt);
            return m;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static readonly PrimitiveType CYL = PrimitiveType.Cylinder;
        static readonly PrimitiveType CUB = PrimitiveType.Cube;
        static readonly PrimitiveType SPH = PrimitiveType.Sphere;
    }
}

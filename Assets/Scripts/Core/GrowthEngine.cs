using System.Collections.Generic;
using UnityEngine;
using SmartFarm.Sensor;

namespace SmartFarm.Core
{
    /// 데이터 기반 생장 엔진
    ///  GrowthRate = Σ(wᵢ × Condition_Scoreᵢ)
    ///  환경 조건 적합도에 따라 식물 스케일이 씨앗(0%) → 성체(100%)로 점진 변화
    public class GrowthEngine : MonoBehaviour
    {
        // ── 환경 변수 가중치 (합 = 1.0) ───────────────────────────────
        const float W_TEMP = 0.35f;
        const float W_HUM  = 0.30f;
        const float W_LUX  = 0.25f;
        const float W_CO2  = 0.10f;

        // ── 최적 생장 구간 & 허용 편차 ────────────────────────────────
        const float T_LO = 22f,  T_HI = 26f,  T_TOL = 10f;
        const float H_LO = 55f,  H_HI = 75f,  H_TOL = 30f;
        const float L_LO = 300f, L_HI = 700f, L_TOL = 300f;
        const float C_LO = 350f, C_HI = 550f, C_TOL = 250f;

        // ── 성장 속도 (완전 성장까지 Time.deltaTime 기준 초) ──────────
        // Time.timeScale 에 따라 F5 가속 시 5배 빠르게 성장
        const float FULL_GROWTH_SECS = 120f;

        // ── 씨앗 초기 스케일 비율 ─────────────────────────────────────
        const float SCALE_SEED = 0.12f;

        // ── 식물 오브젝트 이름 접두어 (구버전 + 신버전 모두 지원) ──────
        static readonly string[] Prefixes =
        {
            // 신버전 과일
            "FStem_", "Tom_", "Berry_", "Citrus_",
            "TCalyx_", "BCalyxA_", "BCalyxB_", "CLeaf_",
            // 구버전 채소/허브
            "PlantA_", "PlantAT_", "PlantBStem_", "PlantBCrown_",
            "PlantC_", "PlantCTop_", "Pot_"
        };

        // ── 공개 데이터 (WorldDisplay 참조용) ────────────────────────
        public float GrowthRate  { get; private set; }  // 현재 성장 효율 0~1
        public float TotalGrowth { get; private set; }  // 전체 평균 성장 진행도 0~1

        // ── 내부 식물 유닛 ────────────────────────────────────────────
        class PlantUnit
        {
            public List<Transform> Parts      = new List<Transform>();
            public List<Vector3>   BaseScales = new List<Vector3>();
            public float           Growth;    // 0 ~ 1
        }

        readonly Dictionary<string, PlantUnit> _units = new Dictionary<string, PlantUnit>();
        SensorData _d;

        // ═════════════════════════════════════════════════════════════
        void Start()
        {
            _d = SensorData.Instance;
            CollectPlants();
        }

        void Update()
        {
            if (_d == null || _units.Count == 0) return;

            GrowthRate = CalcGrowthRate();
            float delta = GrowthRate * (1f / FULL_GROWTH_SECS) * Time.deltaTime;

            float sum = 0f;
            foreach (var unit in _units.Values)
            {
                unit.Growth = Mathf.Clamp01(unit.Growth + delta);
                ApplyScale(unit);
                sum += unit.Growth;
            }
            TotalGrowth = sum / _units.Count;
        }

        // ═════════════════════════════════════════════════════════════
        // 씬에서 식물 오브젝트 수집 및 씨앗 스케일로 초기화
        // ═════════════════════════════════════════════════════════════
        void CollectPlants()
        {
            var room = GameObject.Find("Room2_PlantRoom");
            if (room == null)
            {
                Debug.LogWarning("[GrowthEngine] Room2_PlantRoom 을 찾을 수 없습니다.");
                return;
            }

            foreach (Transform tr in room.GetComponentsInChildren<Transform>(true))
            {
                string key = GetPlantKey(tr.name);
                if (key == null) continue;

                if (!_units.ContainsKey(key))
                    _units[key] = new PlantUnit { Growth = 0f };

                var unit = _units[key];
                Vector3 orig = tr.localScale;
                unit.Parts.Add(tr);
                unit.BaseScales.Add(orig);

                // 씨앗 크기로 초기화
                tr.localScale = orig * SCALE_SEED;
            }

            Debug.Log($"[GrowthEngine] 식물 유닛 {_units.Count}개 초기화 완료 (씨앗 단계)");
        }

        // ── 이름에서 위치 키 추출 ─────────────────────────────────────
        static string GetPlantKey(string name)
        {
            foreach (var p in Prefixes)
            {
                if (!name.StartsWith(p)) continue;
                string rest = name.Substring(p.Length);
                // Tom_ 은 마지막 _fi 인덱스 제거
                if (p == "Tom_")
                {
                    int last = rest.LastIndexOf('_');
                    if (last >= 0) rest = rest.Substring(0, last);
                }
                return rest;
            }
            return null;
        }

        // ═════════════════════════════════════════════════════════════
        // 성장률 계산  GrowthRate = Σ(wᵢ × Condition_Scoreᵢ)
        // ═════════════════════════════════════════════════════════════
        float CalcGrowthRate()
        {
            float t = _d.Temperature, h = _d.Humidity,
                  l = _d.Illuminance, c = _d.CO2;

            float sT = Score(t, T_LO, T_HI, T_TOL);
            float sH = Score(h, H_LO, H_HI, H_TOL);
            float sL = Score(l, L_LO, L_HI, L_TOL);
            float sC = Score(c, C_LO, C_HI, C_TOL);

            return W_TEMP * sT + W_HUM * sH + W_LUX * sL + W_CO2 * sC;
        }

        // 최적 구간 내 = 1.0, 구간 밖으로 나갈수록 선형 감소
        static float Score(float v, float lo, float hi, float tol)
        {
            if (v >= lo && v <= hi) return 1f;
            float dist = v < lo ? lo - v : v - hi;
            return Mathf.Clamp01(1f - dist / tol);
        }

        // ── 스케일 적용 ───────────────────────────────────────────────
        void ApplyScale(PlantUnit unit)
        {
            float s = Mathf.Lerp(SCALE_SEED, 1f, unit.Growth);
            for (int i = 0; i < unit.Parts.Count; i++)
            {
                if (unit.Parts[i] == null) continue;
                unit.Parts[i].localScale = unit.BaseScales[i] * s;
            }
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;
using SmartFarm.Sensor;

namespace SmartFarm.Core
{
    public class ScenarioManager : MonoBehaviour
    {
        static readonly Color ColNormal  = new Color(0.45f, 0.65f, 1.00f);
        static readonly Color ColHeat    = new Color(1.00f, 0.22f, 0.05f);
        static readonly Color ColDrought = new Color(0.80f, 0.45f, 0.10f);
        static readonly Color ColNight   = new Color(0.05f, 0.05f, 0.20f);

        static readonly Color AmbNormal  = new Color(0.01f, 0.02f, 0.04f);
        static readonly Color AmbHeat    = new Color(0.08f, 0.02f, 0.01f);
        static readonly Color AmbDrought = new Color(0.06f, 0.04f, 0.01f);
        static readonly Color AmbNight   = new Color(0.005f, 0.005f, 0.02f);

        Light[] _allLights;

        void Start()
        {
            var root = GameObject.Find("SmartFarm_Lights");
            if (root != null) _allLights = root.GetComponentsInChildren<Light>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) ApplyHeatWave();
            if (kb.f2Key.wasPressedThisFrame) ApplyDrought();
            if (kb.f3Key.wasPressedThisFrame) ApplyNight();
            if (kb.f4Key.wasPressedThisFrame) ApplyReset();
            if (kb.f5Key.wasPressedThisFrame) ToggleSpeed();
        }

        void ApplyHeatWave()
        {
            SensorData.Instance?.SetBase(38f, 65f, 600f, 480f, "폭염 경보");
            SetPlantLights(ColHeat, 6.5f);
            RenderSettings.ambientLight = AmbHeat;
            SensorData.Instance?.Log("F1-HEAT", "온도 38°C 상승 - 폭염 시나리오 활성화");
        }

        void ApplyDrought()
        {
            SensorData.Instance?.SetBase(30f, 20f, 600f, 520f, "가뭄 주의");
            SetPlantLights(ColDrought, 5.0f);
            RenderSettings.ambientLight = AmbDrought;
            SensorData.Instance?.Log("F2-DRY", "습도 20% 하락 - 가뭄 시나리오 활성화");
        }

        void ApplyNight()
        {
            SensorData.Instance?.SetBase(18f, 75f, 50f, 380f, "야간 모드");
            SetPlantLights(ColNight, 0.7f);
            RenderSettings.ambientLight = AmbNight;
            SensorData.Instance?.Log("F3-NIGHT", "조도 50lux - 야간 모드 전환");
        }

        void ApplyReset()
        {
            SensorData.Instance?.SetBase(25f, 70f, 600f, 400f, "정상 운영");
            SetPlantLights(ColNormal, 4.0f);
            RenderSettings.ambientLight = AmbNormal;
            Time.timeScale = 1f;
            if (SensorData.Instance != null) SensorData.Instance.TimeAcceleration = 1f;
            SensorData.Instance?.Log("F4-RESET", "모든 값 초기화 - 정상 운영 복귀");
        }

        void ToggleSpeed()
        {
            bool goFast = Time.timeScale < 3f;
            Time.timeScale = goFast ? 5f : 1f;
            var d = SensorData.Instance;
            if (d == null) return;
            d.TimeAcceleration = Time.timeScale;
            d.ActiveScenario   = goFast ? "가속 모드 (x5)" : "정상 운영";
            d.Log("F5-SPD", goFast ? "시뮬레이션 5배 가속" : "정상 속도 복귀");
        }

        void SetPlantLights(Color col, float intensity)
        {
            if (_allLights == null) return;
            foreach (var lt in _allLights)
                if (lt != null && lt.name.StartsWith("PR_"))
                {
                    lt.color     = col;
                    lt.intensity = intensity;
                }
        }
    }
}

using UnityEngine;
using SmartFarm.Sensor;

namespace SmartFarm.Core
{
    public enum AgentState { Idle, Analyzing, Acting }

    /// FSM 기반 AI 자율 제어 에이전트
    ///  Idle(관찰) → Analyzing(분석) → Acting(대응) → Idle
    public class AgentFSM : MonoBehaviour
    {
        // ── 최적 생장 임계치 ─────────────────────────────────────────
        const float T_MIN = 20f,  T_MAX = 28f;
        const float H_MIN = 50f,  H_MAX = 80f;
        const float L_MIN = 200f, L_MAX = 900f;
        const float C_MAX = 650f;

        // ── 사이클당 보정 강도 ────────────────────────────────────────
        // 사이클 시간 2.8s 기준: F1(38→28°C 10°C) = 5사이클 = 14s ≈ 15s
        //                        F2(20→50% 30%) = 4사이클 = 11.2s + 온도 2.8s ≈ 14s
        const float T_STEP = 2.0f;
        const float H_STEP = 8.0f;
        const float L_STEP = 80f;
        const float C_STEP = 50f;

        // ── 타이밍 (unscaledDeltaTime 기준) ──────────────────────────
        const float IDLE_SECS    = 1.5f;  // 3.0 → 1.5s
        const float ANALYZE_SECS = 0.5f;  // 1.0 → 0.5s
        const float ACTING_SECS  = 0.8f;  // 1.5 → 0.8s
        const float NORMAL_LOG_INTERVAL = 15f; // 30 → 15s

        public AgentState State      { get; private set; } = AgentState.Idle;
        public string     ActionDesc { get; private set; } = "MONITORING";

        SensorData _d;
        float _timer;
        float _noActionTimer;

        void Start()
        {
            _d    = SensorData.Instance;
            _timer = IDLE_SECS;
        }

        void Update()
        {
            if (_d == null) return;
            float dt = Time.unscaledDeltaTime;
            _timer         -= dt;
            _noActionTimer += dt;

            switch (State)
            {
                case AgentState.Idle:
                    if (_timer <= 0f)
                    {
                        State  = AgentState.Analyzing;
                        _timer = ANALYZE_SECS;
                    }
                    break;

                case AgentState.Analyzing:
                    if (_timer <= 0f) RunAnalysis();
                    break;

                case AgentState.Acting:
                    if (_timer <= 0f)
                    {
                        State  = AgentState.Idle;
                        _timer = IDLE_SECS;
                    }
                    break;
            }
        }

        void RunAnalysis()
        {
            // 실제값(노이즈 포함)은 로그 출력용, 결정은 Base값 기반
            // → BaseTemp가 T_MAX에 도달하면 즉시 다음 조건(습도 등)으로 넘어감
            float t = _d.Temperature, h = _d.Humidity,
                  l = _d.Illuminance, c = _d.CO2;
            float bt = _d.BaseTemp, bh = _d.BaseHum,
                  bl = _d.BaseLux,  bc = _d.BaseCO2;
            bool acted = false;

            // 우선순위: 온도 → 습도 → 조도 → CO2
            if (bt > T_MAX)
            {
                _d.BaseTemp = Mathf.Max(T_MAX, bt - T_STEP);
                _d.Log("AI-FAN", $"온도 {t:F1}°C 초과 → 냉각팬 가동 (목표 {_d.BaseTemp:F1}°C)");
                ActionDesc = "냉각 팬 가동";
                acted = true;
            }
            else if (bt < T_MIN)
            {
                _d.BaseTemp = Mathf.Min(T_MIN, bt + T_STEP);
                _d.Log("AI-HTR", $"온도 {t:F1}°C 미달 → 히터 가동 (목표 {_d.BaseTemp:F1}°C)");
                ActionDesc = "히터 가동";
                acted = true;
            }
            else if (bh < H_MIN)
            {
                _d.BaseHum = Mathf.Min(H_MIN, bh + H_STEP);
                _d.Log("AI-SPK", $"습도 {h:F1}% 미달 → 스프링클러 가동 (목표 {_d.BaseHum:F1}%)");
                ActionDesc = "스프링클러";
                acted = true;
            }
            else if (bh > H_MAX)
            {
                _d.BaseHum = Mathf.Max(H_MAX, bh - H_STEP);
                _d.Log("AI-VNT", $"습도 {h:F1}% 초과 → 환기 가동 (목표 {_d.BaseHum:F1}%)");
                ActionDesc = "환기 팬";
                acted = true;
            }
            else if (bl < L_MIN)
            {
                _d.BaseLux = Mathf.Min(L_MIN, bl + L_STEP);
                _d.Log("AI-LED", $"조도 {l:F0}lux 미달 → LED 증광 (목표 {_d.BaseLux:F0}lux)");
                ActionDesc = "LED 증광";
                acted = true;
            }
            else if (bl > L_MAX)
            {
                _d.BaseLux = Mathf.Max(L_MAX, bl - L_STEP);
                _d.Log("AI-LED", $"조도 {l:F0}lux 초과 → LED 감광 (목표 {_d.BaseLux:F0}lux)");
                ActionDesc = "LED 감광";
                acted = true;
            }
            else if (bc > C_MAX)
            {
                _d.BaseCO2 = Mathf.Max(C_MAX, bc - C_STEP);
                _d.Log("AI-VNT", $"CO2 {c:F0}ppm 초과 → 환기 가동 (목표 {_d.BaseCO2:F0}ppm)");
                ActionDesc = "CO2 환기";
                acted = true;
            }

            if (!acted)
            {
                ActionDesc = "MONITORING";
                if (_noActionTimer >= NORMAL_LOG_INTERVAL)
                {
                    _d.Log("AI-OK", "전 환경값 최적 범위 유지 중");
                    _noActionTimer = 0f;
                }
                State  = AgentState.Idle;
                _timer = IDLE_SECS;
            }
            else
            {
                _noActionTimer = 0f;
                State  = AgentState.Acting;
                _timer = ACTING_SECS;
            }
        }
    }
}

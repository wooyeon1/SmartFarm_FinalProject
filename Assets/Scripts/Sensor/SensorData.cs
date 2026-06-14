using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartFarm.Sensor
{
    public class SensorData : MonoBehaviour
    {
        public static SensorData Instance { get; private set; }

        [Header("Environmental Readings")]
        public float Temperature = 25f;
        public float Humidity    = 70f;
        public float Illuminance = 600f;
        public float CO2         = 400f;

        [Header("System Status")]
        public string ActiveScenario   = "정상 운영";
        public float  TimeAcceleration = 1f;

        // ── 이벤트 로그 ───────────────────────────────────────────────
        [Serializable]
        public struct LogEntry
        {
            public string Time;
            public string Type;
            public string Desc;
        }

        [HideInInspector]
        public List<LogEntry> EventLog = new List<LogEntry>();

        // 기준값 (시나리오가 바뀔 때 갱신)
        [HideInInspector] public float BaseTemp = 25f, BaseHum = 70f, BaseLux = 600f, BaseCO2 = 400f;

        float _driftT;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Log("SYSTEM", "SmartFarm 시스템 초기화 완료");
            Log("INIT",   "기본값: 온도 25°C / 습도 70% / 조도 600lux");
        }

        void Update()
        {
            // 0.5초마다 미세 변동 → 실시간 느낌
            _driftT += Time.unscaledDeltaTime;
            if (_driftT < 0.5f) return;
            _driftT = 0f;

            Temperature = Mathf.Clamp(Temperature + UnityEngine.Random.Range(-0.2f, 0.2f), BaseTemp - 2f, BaseTemp + 2f);
            Humidity    = Mathf.Clamp(Humidity    + UnityEngine.Random.Range(-0.4f, 0.4f), BaseHum  - 4f, BaseHum  + 4f);
            Illuminance = Mathf.Clamp(Illuminance + UnityEngine.Random.Range(-5f,   5f),   BaseLux  - 30f,BaseLux  + 30f);
            CO2         = Mathf.Clamp(CO2         + UnityEngine.Random.Range(-1f,   1f),   BaseCO2  - 15f,BaseCO2  + 15f);
        }

        // 시나리오 변경 시 기준값과 현재값 동시 설정
        public void SetBase(float t, float h, float l, float c, string label)
        {
            BaseTemp = Temperature = t;
            BaseHum  = Humidity    = h;
            BaseLux  = Illuminance = l;
            BaseCO2  = CO2         = c;
            ActiveScenario = label;
        }

        public void Log(string type, string desc)
        {
            EventLog.Insert(0, new LogEntry
            {
                Time = DateTime.Now.ToString("HH:mm:ss"),
                Type = type,
                Desc = desc
            });
            if (EventLog.Count > 14) EventLog.RemoveAt(EventLog.Count - 1);
        }
    }
}

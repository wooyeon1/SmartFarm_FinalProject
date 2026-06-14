using UnityEngine;

namespace SmartFarm.Core
{
    public class SlidingDoor : MonoBehaviour
    {
        [SerializeField] Transform _panelL;
        [SerializeField] Transform _panelR;
        [SerializeField] float _detectionRadius = 4f;
        [SerializeField] float _slideDistance   = 2.8f;
        [SerializeField] float _slideSpeed      = 3f;

        Transform _player;
        Vector3   _closedL, _closedR;

        void Start()
        {
            var p = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (p != null) _player = p.transform;

            if (_panelL) _closedL = _panelL.localPosition;
            if (_panelR) _closedR = _panelR.localPosition;
        }

        void Update()
        {
            if (_player == null) return;

            bool open = Vector3.Distance(transform.position, _player.position) < _detectionRadius;

            if (_panelL)
            {
                var target = open ? _closedL + Vector3.left * _slideDistance : _closedL;
                _panelL.localPosition = Vector3.MoveTowards(
                    _panelL.localPosition, target, _slideSpeed * Time.deltaTime);
            }
            if (_panelR)
            {
                var target = open ? _closedR + Vector3.right * _slideDistance : _closedR;
                _panelR.localPosition = Vector3.MoveTowards(
                    _panelR.localPosition, target, _slideSpeed * Time.deltaTime);
            }
        }
    }
}

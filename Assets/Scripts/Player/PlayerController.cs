using UnityEngine;
using UnityEngine.InputSystem;

namespace SmartFarm.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] float _moveSpeed = 5f;
        [SerializeField] float _gravity = -9.81f;
        [SerializeField] float _mouseSensitivity = 0.15f;
        [SerializeField] float _eyeHeight = 1.3f;  // 문 머리 닿지 않도록 낮춤

        CharacterController _cc;
        Transform _cam;
        float _verticalVelocity;
        float _pitch;
        bool _cursorLocked;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
        }

        void Start()
        {
            if (Camera.main != null)
            {
                _cam = Camera.main.transform;
                _cam.SetParent(transform);
                _cam.localPosition = new Vector3(0f, _eyeHeight, 0f);
                _cam.localRotation = Quaternion.identity;
            }
            SetCursorLock(true);
        }

        void Update()
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLock(!_cursorLocked);

            if (_cursorLocked)
            {
                HandleLook();
                HandleMove();
            }
        }

        void HandleLook()
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            transform.Rotate(Vector3.up, delta.x * _mouseSensitivity);
            _pitch -= delta.y * _mouseSensitivity;
            _pitch = Mathf.Clamp(_pitch, -80f, 80f);
            if (_cam != null)
                _cam.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        void HandleMove()
        {
            float h = 0f, v = 0f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) v += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) v -= 1f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) h -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) h += 1f;

            Vector3 move = (transform.right * h + transform.forward * v).normalized * _moveSpeed;

            if (_cc.isGrounded)
                _verticalVelocity = -1f;
            else
                _verticalVelocity += _gravity * Time.deltaTime;

            move.y = _verticalVelocity;
            _cc.Move(move * Time.deltaTime);
        }

        void SetCursorLock(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace VRAutism.Player
{
    public class Player : MonoBehaviour
    {
        [Header("Player Visualization")]
        [SerializeField] private Transform playerVisual;

        [Header("Movement")]
        [SerializeField] private float moveSpeed;
        [SerializeField] private float groundDrag;

        [Header("Ground Check")]
        [SerializeField] private float playerHeight;
        [SerializeField] LayerMask whatIsGround;
        private bool _grounded;


        [SerializeField] private Transform orientation;

        private float _horizontalInput;
        private float _verticalInput;


        private Vector3 _moveDirection;
        private Rigidbody _rb;

        private void Start()
        {
            _rb = GetComponent<Rigidbody>();
            playerVisual.GetComponent<MeshRenderer>().enabled = false;
            transform.eulerAngles = new Vector3(0, 180, 0);
        }

        private void Update()
        {
            // ground check
            _grounded = Physics.Raycast(transform.position, Vector3.down, playerHeight * 0.5f + 0.2f, whatIsGround);


            const float stickDeadZone = 0.19f; // Horizontal and Vertical in InputManager.asset.
            var stick = Gamepad.current?.leftStick.ReadUnprocessedValue() ?? Vector2.zero;
            _horizontalInput = Mathf.Abs(stick.x) > stickDeadZone ? stick.x : 0f;
            _verticalInput = Mathf.Abs(stick.y) > stickDeadZone ? stick.y : 0f;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                var right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
                var left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
                var forward = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed;
                var backward = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed;

                if (right != left)
                    _horizontalInput = right ? 1f : -1f;
                if (forward != backward)
                    _verticalInput = forward ? 1f : -1f;
            }

            SpeedControl();


            if (_grounded)
            {
                _rb.linearDamping = groundDrag;
            }
            else 
            {
                _rb.linearDamping = 0;
            }
        }

        private void FixedUpdate() 
        {
            _moveDirection = orientation.forward * _verticalInput + orientation.right * _horizontalInput;

            _rb.AddForce(10f * moveSpeed * _moveDirection.normalized, ForceMode.Force);
        }

        private void SpeedControl()
        {
            Vector3 flatVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);

            if (flatVel.magnitude > moveSpeed)
            {
                Vector3 limitedVel = flatVel.normalized * moveSpeed;
                _rb.linearVelocity = new Vector3(limitedVel.x, _rb.linearVelocity.y, limitedVel.z);
            }
        }
    }
}

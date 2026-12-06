using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCam : MonoBehaviour
{
    [SerializeField] private float sensX;
    [SerializeField] private float sensY;

    [SerializeField] private Transform orientation;

    private float _xRotation;
    private float _yRotation;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;  
        Cursor.visible = false;
    }

    // Update is called once per frame
    private void Update()
    {
        const float mouseAxisSensitivity = 0.1f; // Mouse X and Mouse Y in InputManager.asset.
        var mouseDelta = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
        float mouseX = mouseDelta.x * mouseAxisSensitivity * Time.deltaTime * sensX;
        float mouseY = mouseDelta.y * mouseAxisSensitivity * Time.deltaTime * sensY;

        _yRotation += mouseX;
        _xRotation -= mouseY;

        _xRotation = Mathf.Clamp(_xRotation, -90f, 90f);

        transform.rotation = Quaternion.Euler(_xRotation, _yRotation, 0);
        orientation.rotation = Quaternion.Euler(0, _yRotation, 0);
    }
}

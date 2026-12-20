using UnityEngine;
using UnityEngine.InputSystem;

namespace IdyllicFantasyNature
{
    public class CameraMovement : MonoBehaviour
    {
        [Range(1f, 10f)]
        [Tooltip("speed of the camera movement")]
        [SerializeField] private float _mouseSensity = 1;

        
        private float _xRotation;
        private float _yRotation;

        [Tooltip("the parent of this object")]
        [SerializeField] private Transform _controller;

        
        private void Start()
        {
            
            Cursor.lockState = Cursor.lockState;
            Cursor.visible = false;
        }

        
        void Update()
        {
            
            Vector2 mouseDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            float mouseX = mouseDelta.x * 0.1f * _mouseSensity;
            float mouseY = mouseDelta.y * 0.1f * _mouseSensity;

            _yRotation += mouseX;
            _xRotation -= mouseY;

            
            _xRotation = Mathf.Clamp(_xRotation, -90f, 90f);

            
            transform.rotation = Quaternion.Euler(_xRotation, _yRotation, 0);

            
            _controller.rotation = Quaternion.Euler(0, _yRotation, 0);
        }
    }
}

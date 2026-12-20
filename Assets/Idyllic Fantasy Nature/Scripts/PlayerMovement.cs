using UnityEngine;
using UnityEngine.InputSystem;

namespace IdyllicFantasyNature
{
    public class PlayerMovement : MonoBehaviour
    {
        [Range(1f, 20f)]
        [SerializeField] private float _movementSpeed;
        [Tooltip("run multiplier of the movement speed")]
        [Range(1f, 20f)]
        [SerializeField] private float _runMultiplier;
        [SerializeField] private float _gravity = -9.81f;
        [Range(1f, 20f)]
        [SerializeField] private float _jumpHeight;

        private CharacterController characterController;
        Vector3 _controllerVelocity;

        
        void Start()
        {
            characterController = GetComponent<CharacterController>();
        }

        
        void Update()
        {
            
            if (characterController.isGrounded && _controllerVelocity.y < 0)
            {
                _controllerVelocity.y = 0;
            }

            
            float moveX = 0f;
            float moveZ = 0f;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveX -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveX += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveZ -= 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveZ += 1f;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 stick = gamepad.leftStick.ReadValue();
                if (Mathf.Abs(stick.x) > Mathf.Abs(moveX)) moveX = stick.x;
                if (Mathf.Abs(stick.y) > Mathf.Abs(moveZ)) moveZ = stick.y;
            }

            
            Vector3 movement = transform.right * moveX + transform.forward * moveZ;
            characterController.Move(movement * _movementSpeed * Time.deltaTime);

            
            _controllerVelocity.y += _gravity * Time.deltaTime;

            
            characterController.Move(_controllerVelocity * Time.deltaTime);

            
            bool jumpPressed = (keyboard != null && keyboard.spaceKey.isPressed) ||
                               (gamepad != null && gamepad.buttonSouth.isPressed);

            if (jumpPressed && characterController.isGrounded)
            {
                _controllerVelocity.y = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            }

            
            bool runPressed = (keyboard != null && keyboard.leftShiftKey.isPressed) ||
                              (gamepad != null && gamepad.leftStickButton.isPressed);

            if (runPressed)
            {
                characterController.Move(movement * Time.deltaTime * _runMultiplier);
            }
        }
    }
}

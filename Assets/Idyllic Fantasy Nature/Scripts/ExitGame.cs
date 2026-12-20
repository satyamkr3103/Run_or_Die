using UnityEngine;
using UnityEngine.InputSystem;

namespace IdyllicFantasyNature
{
    public class ExitGame : MonoBehaviour
    {
        void Update()
        {
            
            if (Keyboard.current != null && Keyboard.current.escapeKey.isPressed)
            {
                Application.Quit();
            }
        }
    }
}

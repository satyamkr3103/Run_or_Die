using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Highlighters
{
    public class FloatingObject : MonoBehaviour
    {
        
        public float amplitude = 0.5f;

        
        public float frequency = 1.0f;

        
        private Vector3 startPos;

        void Start()
        {
            
            startPos = transform.position;
        }

        void Update()
        {
            
            float newYPos = amplitude * Mathf.Sin(Time.time * frequency);
            transform.position = startPos + new Vector3(0, newYPos, 0);
        }
    }
}
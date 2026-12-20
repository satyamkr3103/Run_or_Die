using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Highlighters
{
    public class ObjectOscilate : MonoBehaviour
    {
        public float minX;
        public float maxX;
        public float speed = 1.0f;

        void Update()
        {
            
            float oscillation = Mathf.PingPong(Time.time * speed, 1.0f);

            
            float posX = Mathf.Lerp(minX, maxX, oscillation);

            
            transform.localPosition = new Vector3(posX, transform.localPosition.y, transform.localPosition.z);
        }

    }
}
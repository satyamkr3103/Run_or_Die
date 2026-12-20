using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace Highlighters
{
    public class TestSceneManager : MonoBehaviour
    {
        public List<GameObject> objectsToShow = new List<GameObject>();

        public Text text;

        private int currentObjectActiveID = 0;

        
        void Start()
        {
            foreach (var obj in objectsToShow)
            {
                obj.SetActive(false);
            }

            if (objectsToShow.Count > 0) objectsToShow[0].SetActive(true);
        }

        
        void Update()
        {
            if (objectsToShow.Count < 1) return;

            if (text != null) text.text = (currentObjectActiveID + 1).ToString() + " / " + objectsToShow.Count.ToString();

            if (Input.GetKeyDown(KeyCode.LeftArrow))
            {
                Previous();
            }

            if (Input.GetKeyDown(KeyCode.RightArrow))
            {
                Next();
            }
        }

        public void Next()
        {
            foreach (var item in objectsToShow)
            {
                item.SetActive(false);
            }

            
            currentObjectActiveID++;
            currentObjectActiveID = currentObjectActiveID % objectsToShow.Count;

            objectsToShow[currentObjectActiveID].SetActive(true);
        }

        public void Previous()
        {
            foreach (var item in objectsToShow)
            {
                item.SetActive(false);
            }

            
            currentObjectActiveID--;
            if (currentObjectActiveID < 0) currentObjectActiveID = objectsToShow.Count - 1;

            objectsToShow[currentObjectActiveID].SetActive(true);
        }
    }
}
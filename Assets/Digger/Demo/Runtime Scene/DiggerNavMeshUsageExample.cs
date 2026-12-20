using Digger.Modules.Runtime.Sources;
using UnityEngine;

namespace Digger
{
    
    
    
    public class DiggerNavMeshUsageExample : MonoBehaviour
    {
        public KeyCode keyToUpdateNavMesh = KeyCode.N;
        private DiggerNavMeshRuntime diggerNavMeshRuntime;

        private void Start()
        {
            diggerNavMeshRuntime = FindObjectOfType<DiggerNavMeshRuntime>();
            if (!diggerNavMeshRuntime) {
                enabled = false;
                Debug.LogWarning("DiggerNavMeshUsageExample requires DiggerNavMeshRuntime component to be setup in the scene. DiggerNavMeshUsageExample will be disabled.");
                return;
            }

            
            diggerNavMeshRuntime.CollectNavMeshSources();
        }

        private void Update()
        {
            if (Input.GetKeyDown(keyToUpdateNavMesh)) {
                
                diggerNavMeshRuntime.UpdateNavMeshAsync(() => Debug.Log("NavMesh has been updated."));
                Debug.Log("NavMesh is updating...");
            }
        }
    }
}
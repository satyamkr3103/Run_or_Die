using System;
using System.Collections;
using System.Collections.Generic;
using Digger.Modules.Core.Sources;
using Digger.Modules.Core.Sources.Operations;
using Unity.Jobs;
using UnityEngine;

namespace Digger.Modules.Runtime.Sources
{
    
    
    
    
    [DefaultExecutionOrder(-10)]
    [AddComponentMenu("Digger/Digger Master Runtime")]
    public class DiggerMasterRuntime : ADiggerRuntimeMonoBehaviour
    {
        public bool enablePersistence;
        private DiggerSystem[] diggerSystems;

        private bool isRunningAsync;
        private readonly Queue<ModificationParameters> buffer = new Queue<ModificationParameters>();
        private int bufferSize = 1;

        private readonly BasicOperation basicOperation = new BasicOperation();
        private readonly KernelOperation kernelOperation = new KernelOperation();

        
        
        
        public bool IsRunningAsync => isRunningAsync;

        public int BufferSize {
            get => bufferSize;
            set => bufferSize = Math.Max(1, value);
        }

        
        
        
        
        public void Modify<T>(IOperation<T> operation) where T : struct, IJobParallelFor
        {
            if (isRunningAsync) {
                Debug.LogError("Cannot Modify as asynchronous modification is already in progress");
                return;
            }

            foreach (var diggerSystem in diggerSystems) {
                diggerSystem.Modify(operation);
            }
        }


        
        
        
        
        
        
        
        
        
        
        
        
        public void Modify(Vector3 position, BrushType brush, ActionType action, int textureIndex, float opacity,
            float size, float stalagmiteHeight = 8f, bool stalagmiteUpsideDown = false, bool opacityIsTarget = false)
        {
            if (action == ActionType.Smooth && brush != BrushType.Sphere) {
                Debug.LogError("Smooth action only supports Sphere brush");
                return;
            }

            var p = new ModificationParameters
            {
                Position = position,
                Brush = brush,
                Action = action,
                TextureIndex = textureIndex,
                Opacity = opacity,
                Size = size,
                StalagmiteUpsideDown = stalagmiteUpsideDown,
                OpacityIsTarget = opacityIsTarget,
                Callback = null
            };

            if (action == ActionType.Smooth || action == ActionType.BETA_Sharpen) {
                kernelOperation.Params = p;
                Modify(kernelOperation);
            } else {
                basicOperation.Params = p;
                Modify(basicOperation);
            }
        }

        
        
        
        
        
        
        
        public IEnumerator ModifyAsync<T>(IOperation<T> operation, Action callback = null) where T : struct, IJobParallelFor
        {
            if (isRunningAsync) {
                Debug.LogError("Cannot Modify as asynchronous modification is already in progress");
                yield break;
            }

            isRunningAsync = true;

            foreach (var diggerSystem in diggerSystems) {
                var area = operation.GetAreaToModify(diggerSystem);
                if (!area.NeedsModification)
                    continue;

                yield return diggerSystem.ModifyAsync(operation);
            }

            foreach (var diggerSystem in diggerSystems) {
                var area = operation.GetAreaToModify(diggerSystem);
                if (!area.NeedsModification)
                    continue;

                diggerSystem.ApplyModify();
            }

            isRunningAsync = false;
            callback?.Invoke();
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        public IEnumerator ModifyAsync(Vector3 position, BrushType brush, ActionType action, int textureIndex, float opacity,
            float size, float stalagmiteHeight = 8f, bool stalagmiteUpsideDown = false, bool opacityIsTarget = false, Action callback = null)
        {
            if (action == ActionType.Smooth && brush != BrushType.Sphere) {
                Debug.LogError("Smooth action only supports Sphere brush");
                brush = BrushType.Sphere;
            }

            var p = new ModificationParameters
            {
                Position = position,
                Brush = brush,
                Action = action,
                TextureIndex = textureIndex,
                Opacity = opacity,
                Size = size,
                StalagmiteUpsideDown = stalagmiteUpsideDown,
                OpacityIsTarget = opacityIsTarget,
                Callback = callback
            };

            if (action == ActionType.Smooth || action == ActionType.BETA_Sharpen) {
                kernelOperation.Params = p;
                return ModifyAsync(kernelOperation, callback);
            }

            basicOperation.Params = p;
            return ModifyAsync(basicOperation, callback);
        }

        
        
        public IEnumerator ModifyAsync(ModificationParameters p)
        {
            return ModifyAsync(p.Position, p.Brush, p.Action, p.TextureIndex, p.Opacity, p.Size.x, p.Size.y, p.StalagmiteUpsideDown, p.OpacityIsTarget, p.Callback);
        }

        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        
        public bool ModifyAsyncBuffured(Vector3 position, BrushType brush, ActionType action, int textureIndex, float opacity,
            float size, float stalagmiteHeight = 8f, bool stalagmiteUpsideDown = false, bool opacityIsTarget = false, Action callback = null)
        {
            if (buffer.Count >= BufferSize) {
                return false;
            }

            return ModifyAsyncBuffured(new ModificationParameters
            {
                Position = position,
                Brush = brush,
                Action = action,
                TextureIndex = textureIndex,
                Opacity = opacity,
                Size = size,
                StalagmiteUpsideDown = stalagmiteUpsideDown,
                OpacityIsTarget = opacityIsTarget,
                Callback = callback
            });
        }

        
        
        public bool ModifyAsyncBuffured(ModificationParameters parameters)
        {
            if (buffer.Count >= BufferSize) {
                return false;
            }

            buffer.Enqueue(parameters);
            return true;
        }

        private void Update()
        {
            if (!isRunningAsync && buffer.Count > 0) {
                var parameters = buffer.Dequeue();
                StartCoroutine(ModifyAsync(parameters));
            }
        }

        
        
        
        public void PersistAll()
        {
            if (isRunningAsync) {
                Debug.LogError("Cannot Persist as asynchronous modification is already in progress");
                return;
            }

            if (!Application.isEditor) {
                foreach (var diggerSystem in diggerSystems) {
                    diggerSystem.PersistAtRuntime();
                }
            } else {
                Debug.Log("Digger 'PersistAll' method has no effect in Unity editor");
            }
        }

        
        
        
        public void DeleteAllPersistedData()
        {
            if (!Application.isEditor) {
                foreach (var diggerSystem in diggerSystems) {
                    diggerSystem.DeleteDataPersistedAtRuntime();
                }
            } else {
                Debug.Log("Digger 'DeleteAllPersistedData' method has no effect in Unity editor");
            }
        }

        
        
        
        
        
        public void SetPersistenceDataPathPrefix(string pathPrefix)
        {
            
            foreach (var diggerSystem in FindObjectsOfType<DiggerSystem>()) {
                diggerSystem.PersistenceSubPath = pathPrefix;
            }
        }

        
        
        
        
        
        
        public void SetupRuntimeTerrain(Terrain terrain, string guid = null)
        {
            var existingDiggerSystem = FindObjectOfType<DiggerSystem>();
            if (!existingDiggerSystem) {
                Debug.LogError(
                    "SetupRuntimeTerrain needs at least one terrain to be already setup with Digger. You must have at least one terrain with Digger on it " +
                    "to be able to setup other terrains at runtime");
                return;
            }

            var go = new GameObject("Digger");
            go.transform.parent = terrain.transform;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var diggerSystem = go.AddComponent<DiggerSystem>();

            diggerSystem.Guid = guid;
            diggerSystem.PreInit(true);

            diggerSystem.PersistenceSubPath = existingDiggerSystem.PersistenceSubPath;
            diggerSystem.Materials = existingDiggerSystem.Materials;
            diggerSystem.TerrainTextures = existingDiggerSystem.TerrainTextures;
            diggerSystem.Terrain.terrainData.enableHolesTextureCompression = false;
            diggerSystem.Terrain.materialTemplate = existingDiggerSystem.Terrain.materialTemplate;

            diggerSystem.Init(Application.isEditor ? LoadType.Minimal : LoadType.Minimal_and_LoadVoxels);
            RefreshTerrainList();
        }

        
        
        
        
        public void RefreshTerrainList()
        {
            diggerSystems = FindObjectsOfType<DiggerSystem>();
        }

        private void Awake()
        {
            diggerSystems = FindObjectsOfType<DiggerSystem>();
            foreach (var diggerSystem in diggerSystems) {
                Init(diggerSystem);
            }
        }

        private void Init(DiggerSystem diggerSystem)
        {
            if (diggerSystem.IsInitialized)
                return;

            diggerSystem.Terrain.terrainData.enableHolesTextureCompression = false;
            diggerSystem.PreInit(enablePersistence);
            diggerSystem.Init(Application.isEditor ? LoadType.Minimal : LoadType.Minimal_and_LoadVoxels);
        }
    }
}
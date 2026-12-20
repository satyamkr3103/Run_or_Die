


using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

#if __MICROSPLAT__
using JBooth.MicroSplat;
#endif

namespace sc.terrain.proceduralpainter
{
    [ExecuteInEditMode]
    public partial class TerrainPainter : MonoBehaviour
    {
        public const string Version = "1.0.5";
        public static TerrainPainter Current;

        public Terrain[] terrains = new Terrain[0];
        [Attributes.ResolutionDropdown(64, 1024)] 
        public int splatmapResolution = 256;
        [Attributes.ResolutionDropdown(16, 2048)]
        [Tooltip("The color/base map is a pre-rendered texture for the terrain color. This is shown on the terrain in the distance. High resolutions usually have little benefit")]
        public int colorMapResolution = 256;

        public List<LayerSettings> layerSettings = new List<LayerSettings>();

        
        
        
        [Tooltip("Automatically repaint the terrains if their heightmap is modified. Repaints when the left-mouse button is released")]
        public bool autoRepaint;
        public List<TerrainChangeListener> terrainListeners = new List<TerrainChangeListener>();
        public Bounds bounds;
        
#if VEGETATION_STUDIO_PRO
        [Tooltip("Refreshes the vegetation systems after painting. If vegetation items use terrain layers masks, this is useful")]
        public bool refreshVegetationOnPaint;
#endif
        #if __MICROSPLAT__
        [Tooltip("Assign the TextureArrayConfig asset here. Adding, removing or re-ordering layers will be also be applied to the texture array")]
        public TextureArrayConfig msTexArray;
        #endif
        
        [SerializeField]
        
        private Shader filterShader;
        
        public delegate void TerrainRepaintEvent(Terrain terrain);
        
        
        
        public static event TerrainRepaintEvent OnTerrainRepaint;

        private void Reset()
        {
            filterShader = Shader.Find("Hidden/TerrainPainter/Modifier");
        }
        
        private void OnEnable()
        {
            Current = this;
        }

        private void OnDisable()
        {
            Dispose();
        }

        
        
        
        public void ResizeSplatmaps()
        {
            
            
            foreach (Terrain terrain in terrains)
            {
                if(terrain) terrain.terrainData.alphamapResolution = splatmapResolution;
            }
        }
        
        public void RecalculateBounds()
        {
            bounds = Utilities.RecalculateBounds(terrains);
        }

        [ContextMenu("Assign active terrains")]
        public void AssignActiveTerrains()
        {
            SetTargetTerrains(Terrain.activeTerrains);
            RepaintAll();
        }

        public void SetTargetTerrains(Terrain[] terrains)
        {
            this.terrains = terrains;
            RecalculateBounds();
        }

        
        
        
        
        public void RepaintAll(bool syncCPU = false)
        {
            if (layerSettings.Count == 0) return;

            ResizeSplatmaps();

            foreach (Terrain terrain in terrains)
            {
                if (!terrain)
                {
                    Debug.LogError("Missing terrain assigned to TerrainPainter", this);
                    continue;
                }
                
                RepaintTerrain(terrain, syncCPU);
            }
            
            
        }

        public void Dispose()
        {
            ModifierStack.Dispose();
        }

        
        
        
        
        
        public void RepaintTerrain(Terrain terrain, bool syncCPU = false)
        {
            if (layerSettings.Count == 0 || terrain == null) return;
            
            ModifierStack.Configure(terrain, bounds, splatmapResolution);
            
            ModifierStack.ProcessLayers(terrain, layerSettings);

            ApplyStampsToTerrain(terrain);
            
            
            terrain.terrainData.baseMapResolution = colorMapResolution;
            terrain.terrainData.SetBaseMapDirty();

            RefreshVegetation(terrain);

            OnTerrainRepaint?.Invoke(terrain);

            if (syncCPU) FinalizeTerrain(terrain);

#if UNITY_EDITOR
            EditorUtility.SetDirty(terrain.terrainData);
#endif
        }

        private void RefreshVegetation(Terrain terrain)
        {
#if VEGETATION_STUDIO_PRO
            AwesomeTechnologies.VegetationStudio.VegetationStudioManager manager = AwesomeTechnologies.VegetationStudio.VegetationStudioManager.Instance;

            if (refreshVegetationOnPaint && manager)
            {
#if UNITY_2019_1_OR_NEWER
                
                terrain.terrainData.SyncTexture(TerrainData.AlphamapTextureName);
#endif
                foreach (AwesomeTechnologies.VegetationSystem.VegetationSystemPro sys in manager.VegetationSystemList)
                {
                    if (sys == null) continue;
                    
                    sys.ClearCache();
                    sys.RefreshTerrainArea(terrain.terrainData.bounds);
                }
#if UNITY_EDITOR
                SceneView.RepaintAll();
#endif
            }
#endif
        }

        public void CreateSettingsForLayer(TerrainLayer layer)
        {
            LayerSettings s = new LayerSettings();
            s.layer = layer;
            s.modifierStack = new List<Modifier>();
            
            layerSettings.Insert(0, s);

            SetTerrainLayers();
        }

        
        
        
        
        public void SetAutoRepaint(bool value)
        {
            autoRepaint = value;
            
            if (value)
            {
                RemoveTerrainListeners();

                foreach (Terrain terrain in terrains)
                {
                    TerrainChangeListener listener = terrain.GetComponent<TerrainChangeListener>();
                    if (!listener) listener = terrain.gameObject.AddComponent<TerrainChangeListener>();

                    listener.terrain = terrain;
                    this.terrainListeners.Add(listener);
                }
            }
            else
            {
                RemoveTerrainListeners();
            }
        }

        private void RemoveTerrainListeners()
        {
            for (int i = 0; i < terrainListeners.Count; i++)
            {
                DestroyImmediate(terrainListeners[i]);
            }
            
            terrainListeners.Clear();
        }
        
        
        
        
        [ContextMenu("Set terrain layers")]
        public void SetTerrainLayers()
        {
            TerrainLayer[] layers = Utilities.SettingsToLayers(layerSettings);
            
            foreach (Terrain terrain in terrains)
            {
                terrain.terrainData.terrainLayers = layers;
                terrain.terrainData.SetBaseMapDirty();
                
#if UNITY_EDITOR
                EditorUtility.SetDirty(terrain.terrainData);
#endif
            }
        }

        
        
        
        
        public void FinalizeChanges()
        {
            foreach (Terrain terrain in terrains)
            {
                FinalizeTerrain(terrain);
            }
        }

        private void FinalizeTerrain(Terrain terrain)
        {
            terrain.terrainData.SetBaseMapDirty();
            terrain.terrainData.SyncTexture(TerrainData.AlphamapTextureName);
                
#if UNITY_EDITOR
            EditorUtility.SetDirty(terrain.terrainData);
#endif
        }
        
        #region Virtual
        
        private void ApplyStampsToTerrain(Terrain terrain)
        {
            ApplyStamps(terrain);
        }

        partial void ApplyAllStamps();

        partial void ApplyStamps(Terrain terrain);
        #endregion
    }
}
using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LabEnvironment
{
    // All state is local to this scene. The baked data is registered in both Edit and Play Mode.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class LabDirector : MonoBehaviour
    {
        public enum TimeOfDay { SummerAfternoon, DuskTwilight, MidnightExperiment }
        [Serializable] public class Rig
        {
            public Light sun;
            public Color sky, equator, ground, background;
            public Material[] skyline;
            public Material tube, pendant;
            public Material[] palette;
        }
        public Rig[] rigs;
        public Camera[] shots;
        public Renderer[] cutaway, fixtures;
        public Renderer skylineRenderer;
        public Renderer[] paintedObjects;
        public NavMeshData navigation;
        public Transform collisionRoot;
        public Vector3[] route;
        [HideInInspector] public TimeOfDay activeTime;
        [HideInInspector] public int activeShot;
        NavMeshDataInstance instance;
        void OnEnable()
        {
            if(navigation && !instance.valid) instance=NavMesh.AddNavMeshData(navigation);
            if(rigs!=null && rigs.Length==3 && rigs[0].sun && shots!=null && shots.Length==5)
            {
                SetTime(activeTime);
                SetShot(activeShot);
            }
        }
        void OnDisable(){ if(instance.valid) instance.Remove(); }
        public void SetTime(TimeOfDay when)
        {
            activeTime=when;
            var r=rigs[(int)when];
            foreach(var item in rigs) item.sun.transform.parent.gameObject.SetActive(item==r);
            RenderSettings.sun=r.sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=r.sky;
            RenderSettings.ambientEquatorColor=r.equator;
            RenderSettings.ambientGroundColor=r.ground;
            skylineRenderer.sharedMaterials=r.skyline;
            foreach(var f in fixtures)
            {
                var a=f.sharedMaterials;
                for(int i=0;i<a.Length;i++) if(a[i].name.StartsWith("15 Tube")) a[i]=(r.pendant && f.transform.parent.name.Contains("Pendant"))?r.pendant:r.tube;
                f.sharedMaterials=a;
            }
            if(paintedObjects!=null && r.palette!=null && r.palette.Length>0)
            {
                // Swap only the assigned Lab slots. Never edit shared material settings at runtime.
                foreach(var obj in paintedObjects)
                {
                    if(!obj) continue;
                    var slots=obj.sharedMaterials;
                    bool dirty=false;
                    for(int i=0;i<slots.Length;i++)
                    {
                        if(!slots[i])continue;
                        int k=-1;
                        foreach(var group in rigs)
                        {
                            k=Array.IndexOf(group.palette,slots[i]);
                            if(k>=0)break;
                        }
                        if(k<0 || slots[i]==r.palette[k]) continue;
                        slots[i]=r.palette[k]; dirty=true;
                    }
                    if(dirty)obj.sharedMaterials=slots;
                }
            }
            foreach(var c in shots) c.backgroundColor=r.background;
        }
        public void SetShot(int index)
        {
            if(index<0 || index>=shots.Length) return;
            activeShot=index;
            for(int i=0;i<shots.Length;i++) shots[i].gameObject.SetActive(i==index);
            foreach(var o in cutaway) o.forceRenderingOff=index==4;
        }
        [ContextMenu("Time/SummerAfternoon")] public void SummerAfternoon()=>SetTime(TimeOfDay.SummerAfternoon);
        [ContextMenu("Time/DuskTwilight")] public void DuskTwilight()=>SetTime(TimeOfDay.DuskTwilight);
        [ContextMenu("Time/MidnightExperiment")] public void MidnightExperiment()=>SetTime(TimeOfDay.MidnightExperiment);
    }
}

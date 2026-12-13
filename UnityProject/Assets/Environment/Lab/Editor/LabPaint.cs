using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using LabEnvironment;
using V=UnityEngine.Vector3;

public static partial class LabBuild
{
    // Periodic value noise plus curved, dry-brush strokes. The original paper, wood and
    // upholstery albedos stay untouched. This tile is multiplied in lilToon's third layer.
    static Texture2D WashTile()
    {
        const string file=Dir+"Textures/OldPlasterWash.png";
        const int W=1024;
        var rng=new System.Random(101337);
        float RandomValue()=>(float)rng.NextDouble();
        float[] lattice=new float[256*256];
        for(int i=0;i<lattice.Length;i++)lattice[i]=RandomValue();
        float N(float u,float v,int nx,int ny)
        {
            float x=(u+8)*nx,y=(v+8)*ny;
            int ix=(int)x,iy=(int)y;
            float dx=x-ix,dy=y-iy;
            dx=dx*dx*(3-2*dx);dy=dy*dy*(3-2*dy);
            int i0=ix%nx,i1=(ix+1)%nx,j0=iy%ny*256,j1=(iy+1)%ny*256;
            return Mathf.LerpUnclamped(Mathf.LerpUnclamped(lattice[i0+j0],lattice[i1+j0],dx),
                Mathf.LerpUnclamped(lattice[i0+j1],lattice[i1+j1],dx),dy);
        }
        var brush=new float[W*W];
        for(int i=0;i<900;i++)
        {
            int x=(int)(RandomValue()*W),y=(int)(RandomValue()*W);
            float angle=(RandomValue()-.5f)*.9f+(i%6==0?1.57f:0);
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            int a=11+(int)(RandomValue()*67),b=3+(int)(RandomValue()*22);
            float value=(RandomValue()-.5f)*.184f;
            for(int j=-a;j<=a;j++)
            for(int k=-b;k<=b;k++)
            {
                float u=(float)j/a,v=(float)k/b;
                float brim=Mathf.Clamp01((1-u*u-v*v+.18f*N(v,u,34,3))*4);
                float bend=k+.24f*b*(1-u*u);
                int ix=(x+Mathf.RoundToInt(c*j-s*bend))&(W-1);
                int iy=(y+Mathf.RoundToInt(s*j+c*bend))&(W-1);
                brush[iy*W+ix]+=brim*value*(.53f+.47f*N(u,v,1,16));
            }
        }
        var pixels=new Color32[W*W];
        for(int j=0;j<W;j++)
        for(int i=0;i<W;i++)
        {
            float u=(float)i/W,v=(float)j/W;
            float x=u+.057f*N(u,v,7,5)+.011f*N(u,v,23,29);
            float y=v+.045f*N(v,u,5,7)+.008f*N(u,v,26,34);
            float wash=.38f*N(x,y,5,6)+.28f*N(x,y,14,19)+.21f*N(x,y,31,37)+.13f*N(x,y,70,81);
            float tint=N(y,x,6,9)-.5f;
            float waterline=Mathf.Exp(-Mathf.Abs(wash-.385f)*48);
            float pigment=.557f+.79f*(wash-.5f)-.047f*waterline+brush[i+j*W]+.034f*(N(x,y,98,124)-.5f);
            pixels[i+j*W]=new Color(pigment+.085f*tint,pigment-.016f*tint,pigment-.14f*tint-.022f).gamma;
        }
        var tile=new Texture2D(W,W,TextureFormat.RGB24,false);
        tile.SetPixels32(pixels);tile.Apply();
        File.WriteAllBytes(file,tile.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tile);
        AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
    }
    static void PaintSurface(Material m,string name,int slot,Texture wash)
    {
        bool day=slot==0,night=slot==2;
        bool room=name=="plaster"||name=="iron"||name=="tile"||name=="linen"||name=="rose"||name.StartsWith("board");
        bool rim=name=="oak"||name=="enamel"||name=="zinc"||name=="ivory"||name=="sage"||
            name=="bakelite"||name=="mint"||name=="cedar"||name.EndsWith("_Matte");
        bool coats=room||rim||name=="kraft"||name=="parcel"||name=="cool"||name=="felt"||name=="ochre"||name=="brick"||name=="blue";
        if(name=="Street glass")return;
        m.SetFloat("_ShadowBorder",room?.56f:.53f);
        m.SetFloat("_ShadowBlur",room?.17f:.12f);
        m.SetFloat("_Shadow2ndBorder",.295f);m.SetFloat("_Shadow2ndBlur",room?.154f:.108f);
        m.SetFloat("_ShadowEnvStrength",.065f);
        m.SetFloat("_LightMaxLimit",2.05f);
        m.SetFloat("_LightMinLimit",.013f);
        m.SetColor("_ShadowColor",RGB(day?"ACBDC1":night?"8194BC":"9B9DC1"));
        m.SetColor("_Shadow2ndColor",RGB(day?"707E87":night?"515E8A":"626390"));
        m.SetFloat("_ShadowBorderRange",.019f);
        m.SetColor("_ShadowBorderColor",RGB(day?"F5D798":night?"709EE6":"FF9652"));
        if(coats)
        {
            m.SetFloat("_UseMain3rdTex",1);
            m.SetTexture("_Main3rdTex",wash);
            m.SetTextureScale("_Main3rdTex",Vector2.one*(name=="plaster"?.52f:name.EndsWith("_Matte")?1.84f:.68f));
            m.SetFloat("_Main3rdTexBlendMode",3);
            m.SetFloat("_Main3rdTex_UVMode",0);
            m.SetColor("_Color3rd",new Color(1.72f,1.71f,1.70f,name=="plaster"?.405f:room?.46f:.365f));
        }
        m.SetFloat("_UseRim",rim?1:0);
        if(rim)
        {
            var col=RGB(day?"FFF0BB":night?"8ECAFF":"FFB063").linear;
            col.a=night?.165f:.21f;
            m.SetColor("_RimColor",col); m.SetFloat("_RimBorder",.73f);m.SetFloat("_RimBlur",.185f);
            m.SetFloat("_RimEnableLighting",.76f);m.SetFloat("_RimDirStrength",.79f);
            m.SetFloat("_UseBacklight",1);
            col.a=.096f; m.SetColor("_BacklightColor",col);m.SetFloat("_BacklightBlur",.11f);
            m.SetFloat("_BacklightBorder",.59f);m.SetFloat("_BacklightDirectivity",7.5f);
        }
        if(name=="counter")Emission(m,new Color(night?5.8f:4.7f,night?2.54f:2.86f,.78f));
        if(name=="phone")Emission(m,new Color(1.02f,1.88f,1.81f));
        if(name=="terminal")Emission(m,new Color(.55f,night?3.58f:2.19f,night?2.28f:1.55f));
        if(name=="standby")Emission(m,new Color(.115f,.17f,.235f));
        if(name=="16 Phosphor")Emission(m,new Color(.21f,1.56f,1.37f));
        EditorUtility.SetDirty(m);
    }
    static void PaintSky()
    {
        // Camera-facing side is -X. UV +U points south when looking east.
        var r=d.skylineRenderer;
        float half=3.10f, h=half*9/16, yc=1.275f, zc=-1.24f;
        V Pt(float u,float v)=>r.transform.InverseTransformPoint(new V(3.045f,yc+h*v,zc-half*u));
        var board=new Mesh{name="EastCityPanel"};
        board.vertices=new[]{Pt(-1,-1),Pt(1,-1),Pt(1,1),Pt(-1,1)};
        board.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
        board.triangles=new[]{0,2,1,0,3,2};
        board.RecalculateBounds();board.RecalculateNormals();board.RecalculateTangents();
        var mf=r.GetComponent<MeshFilter>();
        mf.sharedMesh=Asset(board,"Meshes/EastCityPanel.asset");
        PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
        for(int i=0;i<3;i++)
        {
            var bg=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Textures/City/akihabara_"+folders[i]+".jpg");
            var imp=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(bg));
            if(imp.npotScale!=TextureImporterNPOTScale.None || imp.wrapMode!=TextureWrapMode.Clamp)
            {
                imp.npotScale=TextureImporterNPOTScale.None; imp.wrapMode=TextureWrapMode.Clamp;imp.SaveAndReimport();
            }
            var m=new Material(Shader.Find("lilToon")){name="City_"+folders[i]};
            m.SetFloat("_AsUnlit",1);m.SetFloat("_UseShadow",0);m.SetFloat("_Cull",0);
            m.SetColor("_Color",Color.black);
            Emission(m,i==0?new Color(1.51f,1.48f,1.42f):i==1?new Color(1.88f,1.51f,1.17f):new Color(1.02f,1.12f,1.39f),bg);
            d.rigs[i].skyline=new[]{Asset(m,"Lighting/"+m.name+".mat")};
        }
    }
    static void SetStage(int i)
    {
        bool day=i==0, night=i==2;
        var rig=d.rigs[i]; var group=rig.sun.transform.parent;
        rig.sky=RGB(day?"99ABBD":night?"506FAD":"8D93BF");
        rig.equator=RGB(day?"A1988F":night?"40558D":"857A98");
        rig.ground=RGB(day?"81675B":night?"453559":"655166");
        var sun=rig.sun;
        sun.color=RGB(day?"FFF4DB":night?"6F9AE2":"E5D6EB");
        sun.intensity=day?1.31f:night?.335f:1.04f;
        sun.transform.forward=day?new V(-1,-.525f,.34f):night?new V(-1,-.4f,-.2f):new V(-1,-.363f,-.16f);
        sun.shadowStrength=1;
        Light At(string n,string col,float power,float radius,V pos)
        {
            var l=group.Find(n).GetComponent<Light>();
            l.color=RGB(col); l.intensity=power; l.range=radius; l.transform.position=pos;
            return l;
        }
        var street=At("Street bounce",day?"FFF1D8":night?"69ADFF":"FFA751",day?1.50f:night?.55f:1.15f,4.7f,new V(2.42f,1.78f,-1.57f));
        street.type=LightType.Spot; street.transform.forward=new V(-1,-.50f,.04f);
        street.spotAngle=132; street.innerSpotAngle=78;
        var key=group.Find("Reflected pendant");
        if(!key)key=Add("Reflected pendant",group).transform;
        var bounce=key.GetComponent<Light>();
        if(!bounce)bounce=key.gameObject.AddComponent<Light>();
        bounce.type=LightType.Spot; bounce.color=RGB(night?"FFD6A0":"FFE4B3");
        bounce.transform.position=new V(.1f,1.96f,.80f);
        bounce.transform.forward=new V(.04f,-.77f,.54f);
        bounce.intensity=night?.30f:day?.06f:.12f;
        bounce.range=1.48f;bounce.spotAngle=120;bounce.innerSpotAngle=67;
        var fill=At("Lounge fill",day?"FFF0CD":night?"8AAEFF":"A998F4",day?.62f:night?.57f:.58f,3.5f,new V(-.84f,2.25f,-1.61f));
        fill.type=LightType.Spot;fill.spotAngle=150;fill.innerSpotAngle=96;
        fill.transform.forward=new V(.33f,-1,-.085f);
        var lamp=At("Pendant",day?"FFF2D2":night?"FFE4B6":"FFE2AE",day?1.74f:night?2.45f:1.92f,2.38f,new V(.04f,2.045f,2.085f));
        lamp.type=LightType.Spot;lamp.spotAngle=104;lamp.innerSpotAngle=60;
        lamp.transform.forward=new V(0,-1,-.115f);
        At("Terminal spill","5FFFD9",night?.083f:.055f,1.12f,new V(-.80f,1.06f,1.50f));
        At("Counter spill","FF691E",night?.177f:.08f,1.01f,new V(.54f,1.34f,1.68f));
        var p=group.GetComponent<Volume>().sharedProfile;
        p.TryGet<Bloom>(out var bloom);
        bloom.threshold.Override(day?.79f:night?.73f:.82f); bloom.intensity.Override(day?.41f:night?.40f:.34f);
        bloom.scatter.Override(.74f);
        p.TryGet<ColorAdjustments>(out var grade);
        grade.postExposure.Override(day?.075f:night?.15f:.07f);
        grade.contrast.Override(day?10:night?7:9); grade.saturation.Override(day?2:night?4:5);
        p.TryGet<Vignette>(out var vignette);vignette.intensity.Override(day?.15f:night?.20f:.16f);
        EditorUtility.SetDirty(bloom); EditorUtility.SetDirty(grade); EditorUtility.SetDirty(vignette);
        var tube=rig.tube;
        Emission(tube,day?new Color(2.42f,2.53f,2.51f):night?new Color(.003f,.006f,.009f):new Color(.115f,.135f,.19f));
        tube.SetColor("_Color",day?Color.white:night?RGB("333850"):RGB("767080"));
        EditorUtility.SetDirty(tube);
        var cap=new Material(tube){name="15 Tube Pendant "+folders[i]};
        Emission(cap,night?new Color(4.14f,3.46f,2.44f):new Color(2.14f,2.05f,1.79f));
        rig.pendant=Asset(cap,"Lighting/"+cap.name+".mat");
    }
    static void PaintScene()
    {
        d.SummerAfternoon();d.SetShot(0);
        var wash=WashTile();
        PaintSky();
        var original=AssetDatabase.FindAssets("t:Material",new[]{Dir+"Materials"})
            .Select(guid=>AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(m=>!Outside(m.name) && !m.name.StartsWith("15 Tube") && m.name!="Street glass").OrderBy(m=>m.name).ToArray();
        d.paintedObjects=d.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r!=d.skylineRenderer).Cast<Renderer>().ToArray();
        for(int i=0;i<3;i++)
        {
            var palette=new Material[original.Length];
            for(int j=0;j<original.Length;j++)
            {
                var source=original[j];
                var copy=i==0?source:new Material(source){name=source.name+" "+folders[i]};
                PaintSurface(copy,source.name,i,wash);
                palette[j]=i==0?copy:Asset(copy,"Lighting/Palette/"+copy.name+".mat");
            }
            d.rigs[i].palette=palette;
            SetStage(i);
        }
        var shader=Shader.Find("Hidden/Lab/AnimationPhotography");
        if(!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))throw new Exception("LabFilm shader did not compile");
        var film=new Material(shader){name="LabFilm"};
        film.SetTexture("_Wash",wash);
        film=Asset(film,"Photography/LabFilm.mat");
        foreach(var c in d.shots)
        {
            var fx=c.GetComponent<LabPhotography>();
            if(!fx)fx=c.gameObject.AddComponent<LabPhotography>();
            fx.photography=film;fx.director=d;
            c.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        }
        d.SummerAfternoon();d.SetShot(0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(d.skylineRenderer);
        foreach(var f in d.fixtures) PrefabUtility.RecordPrefabInstancePropertyModifications(f);
        EditorUtility.SetDirty(d);
        Debug.Log($"LAB painted {original.Length} palette slots and {d.shots.Length} cameras");
    }
    public static void ArtDirection()
    {
        ShaderUtil.allowAsyncCompilation=false;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        d=UnityEngine.Object.FindAnyObjectByType<LabDirector>();
        PaintScene();AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new Exception("Scene save failed");
        Play();
    }
}

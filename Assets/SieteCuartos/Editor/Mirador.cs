using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

public static class Mirador
{
    [Serializable] class Piece {
        public string name, finish;
        public float[] rgb, xyz;
        public int[] triangles;
    }
    [Serializable] class Model { public Piece[] parts; }
    const string Root = "Assets/SieteCuartos/";
    const string Generated = Root + "Materiales/";
    static Dictionary<string,Material> materials = new();
    static Material Finish(string key, Color color)
    {
        if (materials.TryGetValue(key,out var found)) return found;
        var mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        mat.SetFloat("_Glossiness",key=="black" ? .72f : .22f);
        if (key=="glass") {
            mat.SetFloat("_Mode",3);
            mat.SetInt("_SrcBlend",(int)BlendMode.One);
            mat.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",0);
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue=3000;
        }
        if (key=="water" || key=="sea" || key=="wood" || key=="stone" || key=="wall" || key=="rose") {
            var tex = new Texture2D(256,256,TextureFormat.RGB24,true);
            bool wet = key=="water" || key=="sea";
            for(int y=0;y<256;y++) for(int x=0;x<256;x++) {
                float noise = Mathf.PerlinNoise(x*.04f,y*.3f);
                float tone = .89f + .1f*noise + .04f*UnityEngine.Random.value;
                if(wet) tone = .57f+.43f*Mathf.PerlinNoise(x*.08f,y*.16f+noise);
                if(key=="wood") tone = .82f+.17f*Mathf.Sin(y*.9f+noise*4);
                if(key=="stone" && (x==0 || y==0)) tone=.71f;
                if(key=="rose") tone = .7f+.3f*Mathf.Cos((Mathf.Abs(x-128)+Mathf.Abs(y-128))*.23f);
                tex.SetPixel(x,y,Color.white*tone);
            }
            tex.Apply();
            AssetDatabase.CreateAsset(tex,Generated+key+".asset");
            mat.mainTexture=tex;
            if(wet) mat.SetFloat("_Glossiness",.84f);
        }
        AssetDatabase.CreateAsset(mat,Generated+key+".mat");
        materials[key]=mat;
        return mat;
    }

    static void Box(string name,Vector3 center,Vector3 size,Material mat)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name=name;
        obj.transform.position=center;
        obj.transform.localScale=size;
        obj.GetComponent<Renderer>().sharedMaterial=mat;
        obj.isStatic=true;
    }

    public static void Build()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Directory.CreateDirectory(Generated);
        AssetDatabase.Refresh();
        UnityEngine.Random.InitState(74);
        var model=JsonUtility.FromJson<Model>(File.ReadAllText(Root+"Editor/Piezas.json"));
        var shell=new GameObject("Pabellon Sculta");
        foreach(var p in model.parts) {
            var mesh=new Mesh {name=p.name};
            var v=new Vector3[p.xyz.Length/3];
            for(int i=0;i<v.Length;i++) v[i]=new Vector3(p.xyz[3*i],p.xyz[3*i+1],-p.xyz[3*i+2]);
            Array.Reverse(p.triangles);
            mesh.vertices=v;
            mesh.triangles=p.triangles;
            mesh.RecalculateNormals();
            Vector3 center=mesh.bounds.center;
            Vector3[] normals=mesh.normals;
            var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++) {
                var n=normals[i];
                uv[i]=new Vector2(Mathf.Abs(n.x)>.7f?v[i].z:v[i].x,Mathf.Abs(n.y)>.7f?v[i].z:v[i].y)*.6f;
                v[i]-=center;
            }
            mesh.vertices=v;
            mesh.uv=uv;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,Generated+p.name+".asset");
            var go=new GameObject(p.name);
            go.transform.SetParent(shell.transform);
            go.transform.position=center;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=Finish(p.name.StartsWith("Cerezo") ? "Flor"+p.finish : p.finish,new Color(p.rgb[0],p.rgb[1],p.rgb[2]).gamma);
            if(v.Length==24 && !p.name.StartsWith("Pasamanos")) go.AddComponent<BoxCollider>();
            else go.AddComponent<MeshCollider>().sharedMesh=mesh;
            go.isStatic=true;
        }
        var glass=Finish("glass",new Color(.58f,.82f,.86f,.1f));
        var frame=materials["trim"];
        Box("Mar",new(0,-5,0),new(800,.1f,800),Finish("sea",new Color(.37f,.61f,.69f)));
        Box("Balcon",new(4,3.41f,-5.26f),new(9,.2f,7.5f),materials["stone"]);
        Box("Cristal",new(4,4.04f,-8.96f),new(9,1.05f,.04f),glass);
        Box("Perfil",new(4,4.58f,-8.96f),new(9,.05f,.05f),frame);
        foreach(float x in new[]{-.48f,8.47f}) {
            Box("Vidrio lateral",new(x,4.04f,-5.24f),new(.04f,1.05f,7.5f),glass);
            Box("Perfil",new(x,4.58f,-5.24f),new(.05f,.05f,7.5f),frame);
        }
        foreach(float x in new[]{-7,-4.2f,1.3f,7}) {
            Box("Ventanal",new(x,5.04f,-1.5f),new(2.68f,3.07f,.025f),glass);
            if(x!=1.3f) Box("Ventanal",new(x,1.64f,-1.5f),new(2.68f,3.28f,.025f),glass);
        }
        Box("Cierre oeste",new(-8.42f,5.04f,2.5f),new(.04f,3.07f,8),glass);
        Box("Baranda piscina",new(-8.46f,.5f,-3.5f),new(.04f,1,20),glass);
        Box("Baranda final",new(-5,.5f,-14.2f),new(6.7f,1,.04f),glass);
        for(int i=0;i<32;i++) if(i%7!=2 && i%7!=6)
            Box("Sostenido",new(3.303f+i*.046f,1.073f,-6.39f),new(.024f,.043f,.13f),materials["black"]);
        for(int i=0;i<2;i++) {
            float x=2+i*4;
            Box("Banco",new(x,3.76f,-5),new(2,.5f,.8f),materials["wood"]);
            Box("Cojin",new(x,4.08f,-5),new(2,.15f,.8f),materials["white"]);
        }
        Box("Mesa exterior",new(4,3.82f,-6.5f),new(2,.62f,1),materials["oak"]);
        var walnut=materials["oak"];
        var ivory=materials["white"];
        var dark=materials["black"];
        var green=Finish("hoja",new Color(.23f,.45f,.27f));
        var brass=Finish("laton",new Color(.79f,.61f,.31f));
        for(int i=0;i<5;i++) {
            float x=1.45f+i*1.12f;
            Box("Frente cajon",new(x,.51f,4.18f),new(1.09f,.045f,.045f),walnut);
            Box("Tirador",new(x,.82f,4.17f),new(.29f,.045f,.06f),brass);
            Box("Junta",new(x-.55f,.5f,4.19f),new(.016f,.95f,.03f),walnut);
        }
        for(int i=0;i<4;i++) {
            Box("Asiento",new(1.75f+i*.85f,.45f,1.02f),new(.56f,.1f,.5f),walnut);
            Box("Respaldo",new(1.75f+i*.85f,.76f,.79f),new(.56f,.62f,.065f),walnut);
            foreach(float side in new[]{-.2f,.2f})
                Box("Pie",new(1.75f+i*.85f+side,.2f,1),new(.045f,.42f,.4f),frame);
        }
        Box("Horno",new(6.34f,1.75f,5.87f),new(.94f,.73f,.16f),dark);
        Box("Tirador horno",new(6.34f,1.99f,5.76f),new(.77f,.035f,.07f),brass);
        Box("Placa",new(5.45f,1.12f,4.62f),new(1.16f,.03f,.63f),dark);
        Box("Fregadero",new(2,1.12f,4.61f),new(.88f,.03f,.53f),frame);
        Box("Grifo",new(2,1.31f,4.94f),new(.045f,.4f,.045f),frame);
        Box("Grifo",new(2,1.51f,4.81f),new(.045f,.045f,.31f),frame);
        Box("Mueble audiovisual",new(-5.6f,3.79f,5.93f),new(3.9f,.52f,.6f),walnut);
        Box("Televisor",new(8.29f,4.91f,2.7f),new(.08f,1.32f,2.32f),dark);
        Box("Alfombra dormitorio",new(4.9f,3.53f,2.9f),new(3.7f,.03f,3.85f),materials["rose"]);
        foreach(float x in new[]{3.1f,6.7f}) {
            Box("Mesa de noche",new(x,3.88f,4.81f),new(.84f,.72f,.68f),walnut);
            Box("Base lampara",new(x,4.44f,4.81f),new(.058f,.44f,.058f),brass);
            Box("Pantalla lampara",new(x,4.74f,4.81f),new(.36f,.33f,.36f),ivory);
        }
        for(int i=0;i<23;i++)
            Box("Liston",new(2.7f+i*.2f,5.03f,6.25f),new(.16f,3,.085f),walnut);
        foreach(var basePos in new Vector3[]{new(-7,0,4),new(7,0,-2),new(1,3.51f,5),new(7,3.51f,-7)}) {
            Box("Maceta",basePos+Vector3.up*.32f,new(.56f,.64f,.56f),ivory);
            for(int i=0;i<13;i++) {
                var leaf=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                leaf.name="Hoja";
                leaf.transform.position=basePos+new Vector3(.22f*Mathf.Sin(i*2.4f),.97f,.22f*Mathf.Cos(i*2.4f));
                leaf.transform.rotation=Quaternion.Euler(0,i*137,32);
                leaf.transform.localScale=new(.16f,.83f+i*.035f,.08f);
                leaf.GetComponent<Renderer>().sharedMaterial=green;
                UnityEngine.Object.DestroyImmediate(leaf.GetComponent<Collider>());
            }
        }
        Box("Atril",new(4,1.27f,-5.94f),new(.83f,.43f,.04f),dark);
        Box("Partitura",new(4,1.3f,-5.97f),new(.65f,.34f,.015f),ivory);
        for(int i=0;i<10;i++) Box("Pentagrama",new(4,1.19f+i*.023f,-5.981f),new(.55f,.005f,.008f),dark);
        Box("Base isla",new(0,-2.69f,0),new(16.6f,4.5f,12.7f),materials["rock"]);
        Box("Panel piano",new(7.9f,1.52f,-5.2f),new(.11f,3.04f,5.4f),materials["teal"]);
        Box("Baranda escalera",new(-3,4.02f,1.1f),new(.05f,1,5.2f),glass);
        Box("Baranda escalera",new(-.2f,4.02f,1.1f),new(.05f,1,5.2f),glass);
        Box("Pasamano",new(-3,4.54f,1.1f),new(.07f,.06f,5.2f),walnut);
        Box("Pasamano",new(-.2f,4.54f,1.1f),new(.07f,.06f,5.2f),walnut);
        var sun=new GameObject("Sol").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.Euler(38,27,0);
        sun.shadows=LightShadows.Soft;
        sun.color=new Color(1,.91f,.82f);
        sun.intensity=.84f;
        RenderSettings.sun=sun;
        RenderSettings.skybox=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.83f,.87f,.94f);
        RenderSettings.ambientEquatorColor=new Color(.63f,.61f,.59f);
        RenderSettings.ambientGroundColor=new Color(.46f,.4f,.35f);
        RenderSettings.fog=true;
        RenderSettings.fogColor=new Color(.79f,.84f,.87f);
        RenderSettings.fogDensity=.011f;
        var player=new GameObject("Visitante");
        player.transform.position=new(-1.84f,.06f,-11);
        var cc=player.AddComponent<CharacterController>();
        cc.height=1.76f;
        cc.center=Vector3.up*.88f;
        cc.radius=.23f;
        cc.stepOffset=.32f;
        cc.skinWidth=.025f;
        var cam=new GameObject("Vista").AddComponent<Camera>();
        cam.tag="MainCamera";
        cam.nearClipPlane=.04f;
        cam.transform.SetParent(player.transform);
        cam.transform.localPosition=Vector3.up*1.63f;
        player.AddComponent<Recorrido>().eyes=cam.transform;
        EditorSceneManager.SaveScene(scene,Root+"Mirador.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scene.path,true)};
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("../Vistas");
        void Photo(string title,Vector3 pos,Vector3 look) {
            cam.transform.position=pos;
            cam.transform.LookAt(look);
            var rt=RenderTexture.GetTemporary(1280,720,24);
            cam.targetTexture=rt;
            cam.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1280,720),0,0);
            File.WriteAllBytes("../Vistas/"+title+".png",tex.EncodeToPNG());
            cam.targetTexture=null;
            RenderTexture.active=null;
            RenderTexture.ReleaseTemporary(rt);
        }
        Photo("Piscina",new(-6,2,-16),new(0,3,-2));
        Photo("Comedor",new(6,1.65f,-1),new(2,1.3f,3.7f));
        Photo("Dormitorio",new(1,5.1f,-.6f),new(4,4.6f,4));
        Photo("Piano",new(.6f,1.65f,-8.55f),new(4,1,-5));
        Photo("Terraza",new(7,5.16f,-3),new(2,4.8f,-7));
        Physics.SyncTransforms();
        cc.enabled=false;
        player.transform.position=new Vector3(-1.55f,.05f,-10);
        cc.enabled=true;
        for(int i=0;i<310;i++) cc.Move(new Vector3(0,-.025f,.05f));
        Debug.Log("Prueba escalera "+player.transform.position);
        AssetDatabase.ExportPackage("Assets/SieteCuartos","../Mirador.unitypackage",ExportPackageOptions.Recurse);
        Debug.Log("MIRADOR OK");
    }
}


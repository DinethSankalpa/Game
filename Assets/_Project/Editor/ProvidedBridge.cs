using UnityEditor;
using UnityEngine;
using System.Linq;

internal static class ProvidedBridge
{
    const string Folder = "Assets/Provided assets/bridge/";
    internal static void Apply(Transform root)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"bridge.fbx");
        var texture = Folder+"Bridge_Normal.jpg";
        var importer = (TextureImporter)AssetImporter.GetAtPath(texture);
        if(importer.textureType != TextureImporterType.NormalMap) {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        var path = Folder+"BridgeDeck.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat) {
            mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Islands/Materials/Bridge_Wood.mat"));
            mat.SetColor("_BaseColor",Color.white);
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Bridge_BaseColor.jpg"));
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness",0.22f);
            AssetDatabase.CreateAsset(mat,path);
        }
        var children = root.Cast<Transform>().ToArray();
        var boards = children.Where(t=>t.name.StartsWith("Plank ")).OrderBy(t=>int.Parse(t.name.Substring(6))).ToArray();
        int split = Enumerable.Range(1,boards.Length-1).OrderByDescending(i=>Vector3.Distance(boards[i-1].position,boards[i].position)).First();
        foreach(var section in new[]{boards.Take(split).ToArray(),boards.Skip(split).ToArray()}) {
            var a=section.First();
            var b=section.Last();
            var pivot = new GameObject("Bridge span").transform;
            pivot.SetParent(root,false);
            var instance=Object.Instantiate(model,pivot,false);
            var mesh=instance.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Bridge");
            mesh.transform.SetParent(pivot,true);
            if(instance!=mesh.gameObject) Object.DestroyImmediate(instance);
            mesh.sharedMaterial=mat;
            var bounds=mesh.bounds;
            var test=mesh.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            var heights=new System.Collections.Generic.List<float>();
            for(int i=-18;i<=18;i++){
                var origin=bounds.center+Vector3.forward*(bounds.extents.z*i/20f)+Vector3.up*5;
                if(test.Raycast(new Ray(origin,Vector3.down),out var hit,10)) heights.Add(hit.point.y);
            }
            Object.DestroyImmediate(test);
            heights.Sort();
            var center=bounds.center;
            center.y=heights[heights.Count/2];
            mesh.transform.position-=center;
            float length=Vector3.Distance(a.position,b.position)+a.localScale.z/0.92f;
            pivot.localScale=new Vector3(3.4f/bounds.size.x,1,length/bounds.size.z);
            pivot.SetPositionAndRotation((a.position+b.position)*0.5f+a.up*0.075f,a.rotation);
        }
        foreach(var t in children) {
            if(t.name.StartsWith("Plank ") || t.name.StartsWith("Handrail ")) {
                Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(t.GetComponent<MeshFilter>());
            } else if(t.name=="Post" || t.name=="Support" || t.name.StartsWith("Beam ")) Object.DestroyImmediate(t.gameObject);
        }
        root.name="Bridge (Provided)";
    }
}

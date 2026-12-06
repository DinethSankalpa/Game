using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Subject22.World;
using System.Linq;
using System.Collections.Generic;

namespace Subject22.EditorTools
{
    internal static class IslandEnvironment
    {
        const string Root = "Island Environment";
        const string Folder = "Assets/_Project/Islands/Surface";
        static Transform world;
        static Material wood, slate, plaster, brass, glass, rock, fir, iron, rust, dark, moss;
        static readonly Vector3 U=Vector3.up;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Material Mat(string n,string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            return WorldAssets.Get("Env_"+n,c,0.17f);
        }
        static Transform Node(Transform parent,string name,Vector3 pos,float yaw=0)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false); t.localPosition=pos;
            t.localRotation=Quaternion.Euler(0,yaw,0);return t;
        }
        static GameObject Part(Transform t,string n,Vector3 p,Vector3 s,Material m,bool solid=false,PrimitiveType type=PrimitiveType.Cube)
        {
            var o=GameObject.CreatePrimitive(type);o.name=n;o.transform.SetParent(t,false);
            o.transform.localPosition=p;o.transform.localScale=s;
            o.GetComponent<Renderer>().sharedMaterial=m;
            if(!solid)Object.DestroyImmediate(o.GetComponent<Collider>());
            return o;
        }
        static void Beam(Transform t,Vector3 a,Vector3 b,float w,Material m)
        {
            var o=Part(t,"Timber",(a+b)/2,V(w,w,(a-b).magnitude),m);
            o.transform.localRotation=Quaternion.LookRotation(b-a);
        }
        static void Lamp(Transform t,Vector3 p,Color c,float power=4)
        {
            Part(t,"Lens",p,V(.18f,.32f,.18f),glass);
            var l=Node(t,"Local light",p).gameObject.AddComponent<Light>();
            l.color=c;l.range=8;l.intensity=power;
        }
        static Transform Site(string name)
        {
            var marker=Object.FindObjectsByType<Transform>().First(o=>o.name=="BO_"+name);
            foreach(Transform c in marker) if(c.name=="Shape"||c.name=="Label")c.gameObject.SetActive(false);
            var t=Node(world,name,marker.position); t.rotation=marker.rotation;return t;
        }
        static void Text(Transform t,string msg,Vector3 pos,float yaw=0)
        {
            var o=Node(t,msg,pos,yaw).gameObject.AddComponent<TextMesh>();
            o.text=msg;o.anchor=TextAnchor.MiddleCenter;o.fontSize=64;o.characterSize=.045f;
            o.color=new Color(1,.84f,.53f);
        }
        [MenuItem("Subject 22/Rebuild Island Environment")]
        internal static void Build()
        {
            if(!GameObject.Find("Island1_Blockout")||!GameObject.Find("Island2_Church"))throw new System.InvalidOperationException("Open Team_Blockout with both playable islands.");
            if(!GameObject.Find("Act1_Bunker"))EditorApplication.ExecuteMenuItem("Subject 22/Build Act I Bunker");
            if(!GameObject.Find("Act1_Bunker"))throw new System.Exception("Bunker required");
            var old=GameObject.Find(Root);
            if(old)Object.DestroyImmediate(old);
            world=Node(null,Root,Vector3.zero);
            LoadPalette();
            Surfaces(); ResolveTerrain(); Bunker(); Cave(); Town(); Wilderness(); Church(); AddChurchBunker(); CampGenerator(); AddUnderstory(); DressCourtyard(); MarketDog();
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        }
        static void LoadPalette()
        {
            wood=Mat("Cedar","74503B"); slate=Mat("Slate","35464B"); plaster=Mat("Lime","C0AD8C");
            brass=Mat("Ochre","CD873D"); rock=Mat("Basalt","544F4B"); fir=Mat("Spruce","315348");
            iron=Mat("Iron","384144"); rust=Mat("Oxide","914A34"); dark=Mat("Shadow","18272D"); moss=Mat("Sage","697650");
            glass=Mat("Amber","FFBC60");glass.EnableKeyword("_EMISSION");glass.SetColor("_EmissionColor",new Color(2.4f,1.15f,.32f));
        }
        internal static void AddChurchBunker()
        {
            world=GameObject.Find(Root).transform;
            const string siteName="Church Bunker Hatch (Campsite 3, fast travel)";
            if(world.Find(siteName))return;
            LoadPalette();
            var site=Site(siteName);
            var lower=Node(site,"Refuge 03",V(0,-12,0));
            var outside=Node(site,"Hatch landing",V(0,.3f,0),180);
            var inside=Node(lower,"Ladder landing",V(0,.08f,1.15f),180);
            var hatch=Part(site,"Service hatch",V(0,.08f,0),V(1.95f,.18f,1.95f),iron,true);
            var enter=hatch.AddComponent<IslandPassage>();
            enter.landing=inside;enter.actionText="Enter church bunker";
            for(int i=-3;i<=3;i++)
                Part(site,"Grip strip",V(i*.23f,.18f,0),V(.07f,.02f,1.5f),i%2==0?brass:slate);
            Part(site,"Marker post",V(1.2f,.8f,.68f),V(.14f,1.6f,.14f),iron,true);
            Lamp(site,V(1.2f,1.7f,.68f),new Color(.44f,.81f,1),1.4f);
            Part(lower,"Floor",V(0,-.12f,0),V(8,.24f,6),slate,true);
            Part(lower,"Ceiling",V(0,3.35f,0),V(8,.3f,6),rock,true);
            foreach(int sign in new[]{-1,1}){
                Part(lower,"End wall",V(0,1.6f,sign*3),V(8,3.2f,.25f),rock,true);
                Part(lower,"Side wall",V(sign*4,1.6f,0),V(.24f,3.2f,6),rock,true);
                Part(lower,"Paint stripe",V(sign*3.86f,1.32f,0),V(.04f,.21f,5.8f),brass);
                Part(lower,"Ladder stile",V(sign*.39f,1.55f,2.54f),V(.08f,3.1f,.08f),iron);
                for(int j=-2;j<=2;j++)Part(lower,"Rib",V(sign*3.78f,1.6f,j*1.24f),V(.14f,3.2f,.13f),iron);
            }
            var ladder=Part(lower,"Return ladder",V(0,1.52f,2.68f),V(.86f,3.04f,.14f),slate,true);
            var leave=ladder.AddComponent<IslandPassage>();
            leave.landing=outside;leave.actionText="Climb to church terrace";
            for(int i=0;i<10;i++)Part(lower,"Rung",V(0,.22f+i*.31f,2.5f),V(.8f,.06f,.08f),brass);
            Part(lower,"Supply desk",V(0,.44f,-2.33f),V(3,.88f,.76f),wood,true);
            Part(lower,"Wayfinding panel",V(0,1.99f,-2.83f),V(3.25f,.7f,.04f),dark);
            Text(lower,"03   /   RESERVE",V(0,1.99f,-2.79f),180);
            Lamp(lower,V(-1.5f,2.64f,-1.72f),new Color(1,.7f,.42f),6);
            Lamp(lower,V(1.9f,2.45f,1.8f),new Color(.35f,.75f,1),4);
            for(int j=0;j<2;j++){
                Part(lower,"Cot",V(-3.1f,.44f+j*1.22f,-.5f),V(1.25f,.18f,2.32f),wood,true);
                Part(lower,"Bedroll",V(-3.1f,.61f+j*1.22f,-.5f),V(1.16f,.17f,2.18f),moss);
            }
            for(int j=0;j<3;j++){
                Part(lower,"Locker",V(3.25f,1,j*1.04f-1),V(.9f,2,.97f),iron,true);
                Part(lower,"Latch",V(2.78f,1.1f,j*1.04f-1),V(.08f,.25f,.06f),brass);
            }
            void Stock(string item,float x,int amount,Material finish){
                var box=Part(lower,item+" case",V(x,1.04f,-2.25f),V(.83f,.32f,.46f),finish,true);
                var pickup=box.AddComponent<Subject22.Items.Pickup>();
                var so=new SerializedObject(pickup);
                var list=so.FindProperty("items");list.arraySize=1;
                var definition=AssetDatabase.LoadAssetAtPath<Subject22.Items.ItemDefinition>("Assets/_Project/Data/Items/"+item+".asset");
                if(!definition)throw new System.InvalidOperationException(item+" missing");
                var row=list.GetArrayElementAtIndex(0);
                row.FindPropertyRelative("item").objectReferenceValue=definition;
                row.FindPropertyRelative("amount").intValue=amount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Stock("Battery",-.72f,2,brass);Stock("Crowbar",.72f,1,rust);
        }
        static void Surfaces()
        {
            WorldAssets.EnsureFolder(Folder);
            var colors=new[]{"696861","886F52","64734B","758455","726E68"};
            var layers=AssetDatabase.FindAssets("t:TerrainLayer",new[]{"Assets/_TerrainAutoUpgrade"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).ToArray();
            for(int i=0;i<layers.Length;i++)
            {
                var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(layers[i]);
                if(layer.diffuseTexture)continue;
                ColorUtility.TryParseHtmlString("#"+colors[i%5],out var tint);
                var tex=new Texture2D(256,256,TextureFormat.RGBA32,true);
                var rng=new System.Random(441+i);
                for(int y=0;y<256;y++)for(int x=0;x<256;x++)
                {
                    float u=x/256f,v=y/256f;
                    float Noise(float k) {
                        float P(float a,float b)=>Mathf.PerlinNoise(41+a*k,22+b*k);
                        return Mathf.Lerp(Mathf.Lerp(P(u,v),P(u-1,v),u),Mathf.Lerp(P(u,v-1),P(u-1,v-1),u),v)-.5f;
                    }
                    float f=1+.46f*Noise(5)+.38f*Noise(19)+.27f*Noise(66)+.17f*((float)rng.NextDouble()-.5f);
                    var col=tint*f;col.a=1;tex.SetPixel(x,y,col);
                }
                tex.Apply();string path=Folder+"/Ground_"+i+".png";
                System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                layer.diffuseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);layer.smoothness=.05f;
                EditorUtility.SetDirty(layer);
            }
        }
        internal static void ResolveTerrain()
        {
            var choices=AssetDatabase.FindAssets("t:TerrainLayer",new[]{"Assets/_TerrainAutoUpgrade"})
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).Select(p=>AssetDatabase.LoadAssetAtPath<TerrainLayer>(p)).ToArray();
            foreach(var terrain in Terrain.activeTerrains)
            {
                var data=terrain.terrainData;
                var layers=data.terrainLayers;
                if(layers.Length!=5 || choices.Length!=5)continue;
                Debug.Log("P2 source "+terrain.name+" "+string.Join(",",layers.Select(l=>l?l.name:"null")));
                if(layers.All(l=>l&&l.diffuseTexture))continue;
                // Keep paint channel order. Map lost source layers to the local terrain palette.
                int[] palette={2,1,4,3,0};
                for(int i=0;i<layers.Length;i++)
                    if(!layers[i] || !layers[i].diffuseTexture)layers[i]=choices[palette[i]];
                data.terrainLayers=layers;
                EditorUtility.SetDirty(data);
                terrain.Flush();
            }
        }
        static void Bunker()
        {
            var room=GameObject.Find("Act1_Bunker/Room").transform;
            var t=Node(world,"Shelter 22 fittings",room.position);t.rotation=room.rotation;
            for(int i=0;i<10;i++)Part(t,"Ladder rung",V(0,.18f+i*.29f,2.84f),V(.65f,.05f,.06f),brass);
            for(int i=-3;i<=3;i++)Part(t,"Ceiling rib",V(i,2.91f,0),V(.085f,.16f,6),iron);
            for(int i=0;i<3;i++)Part(t,"Pipe",V(-3.6f+i*.24f,2.65f,0),V(.13f,.13f,6),i==1?rust:iron);
            Part(t,"Pillow",V(-3.3f,.69f,-2.32f),V(.76f,.18f,.42f),plaster);
            Part(t,"Wool blanket",V(-3.3f,.64f,-1.22f),V(1.02f,.1f,1.25f),moss);
            Part(t,"Exit plate",V(1.3f,1.8f,2.975f),V(1.65f,.58f,.04f),slate);
            Text(t,"22   /   EXIT",V(1.3f,1.8f,2.94f));
            for(int i=0;i<6;i++)Part(t,"Radio grille",V(3.065f,.97f,.18f+i*.055f),V(.02f,.17f,.018f),dark);
            Lamp(t,V(.55f,2.55f,1.8f),new Color(1,.68f,.34f),2);
        }
        static void Door(Transform t,Vector3 pos,float yaw,Transform destination,string label)
        {
            var frame=Node(t,label,pos,yaw);
            var gate=Part(frame,"Passage",V(0,1.3f,0),V(2.6f,2.6f,.24f),dark,true);
            var link=gate.AddComponent<IslandPassage>();link.landing=destination;link.actionText=label;
            foreach(int s in new[]{-1,1})Part(frame,"Jamb",V(s*1.42f,1.4f,0),V(.24f,2.8f,.45f),wood,true);
            Part(frame,"Lintel",V(0,2.82f,0),V(3.4f,.36f,.6f),wood,true);
            Text(frame,label,V(0,1.68f,-.14f));Lamp(frame,V(0,2.45f,-.36f),new Color(1,.63f,.28f));
        }
        static void Cave()
        {
            var t=Node(world,"Splitstone caverns",V(-38,48,43));
            Part(t,"Cavern floor",V(0,-.25f,0),V(17,.5f,36),rock,true);
            Part(t,"Cavern roof",V(0,5,0),V(18,1,37),rock,true);
            Part(t,"Central outcrop",V(0,2.3f,0),V(5,5,22),rock,true);
            var rand=new System.Random(22);
            foreach(int s in new[]{-1,1}){
                Part(t,"Outer wall",V(s*8.5f,2.25f,0),V(1,5,36),rock,true);
                Part(t,"End wall",V(0,2.25f,s*18),V(17,5,1),rock,true);
                for(int i=-8;i<=8;i++){
                    float z=i*2;
                    foreach(float x in new[]{7.9f,2.25f}){
                        if(x<3 && Mathf.Abs(z)>10 || x>7 && s==1 && Mathf.Abs(z)<3) continue;
                        var b=Part(t,"Fractured basalt",V(s*x,2,z),V(2,5.3f,2.7f),i%3==0?slate:rock,true);
                        b.transform.localRotation=Quaternion.Euler(rand.Next(-12,13),rand.Next(-22,23),rand.Next(-10,11));
                    }
                    Part(t,"Vault",V(s*5,4.45f,z),V(6.6f,1.2f,3.6f),slate,false,PrimitiveType.Sphere);
                }
                for(int j=-1;j<=1;j++) Lamp(t,V(s*4,2.65f,j*11),s==1?new Color(.24f,.7f,1):new Color(1,.53f,.24f),9);
            }
            string[] names={"Cave Mouth (Act III)","Bear Arena / Cave Exit","Cave Bypass Exit (Act V)"};
            string[] labels={"Hollow","Bear ridge","Bypass"};
            Vector3[] doors={V(0,0,-17),V(0,0,17),V(7.6f,0,0)};
            float[] angles={180,0,90};
            for(int i=0;i<3;i++){
                var site=Site(names[i]);
                var exit=Node(site,"Surface landing",V(0,.1f,-2),180);
                var terrain=GameObject.Find("Cube (1)").GetComponentInChildren<Terrain>();
                exit.position=V(exit.position.x,terrain.SampleHeight(exit.position)+terrain.transform.position.y+.1f,exit.position.z);
                var inside=Node(t,"Cave landing",doors[i]-Quaternion.Euler(0,angles[i],0)*Vector3.forward*2,angles[i]+180);
                Door(t,doors[i],angles[i],exit,"Exit to "+labels[i]);Door(site,Vector3.zero,0,inside,"Enter cave");
                foreach(int s in new[]{-1,1})Part(site,"Crag",V(s*2.35f,1.15f,.6f),V(2.3f,4.4f,3.8f),rock,false,PrimitiveType.Sphere);
                Part(site,"Overhang",V(0,3.55f,.6f),V(6.8f,1.9f,4),rock,false,PrimitiveType.Sphere);
            }
        }
        static void House(Transform t,float width,float depth,float h,Material wall,Material roof)
        {
            float x=width/2,z=depth/2;
            Part(t,"Stone footing",V(0,-.45f,0),V(width+.2f,1,depth+.2f),rock,true);
            Part(t,"Rear",V(0,h/2,z),V(width,h,.22f),wall,true);
            Part(t,"Door header",V(0,(h+2.45f)/2,-z),V(2,h-2.45f,.22f),wall,true);
            foreach(int s in new[]{-1,1}){
                Part(t,"Side",V(s*x,h/2,0),V(.22f,h,depth),wall,true);
                Part(t,"Front",V(s*(x+1)/2,h/2,-z),V(x-1,h,.22f),wall,true);
                for(int j=0;j<h-1;j+=3){
                    Part(t,"Window recess",V(s*x*.64f,j+1.6f,-z-.13f),V(1.1f,1.45f,.08f),dark);
                    Part(t,"Mullion",V(s*x*.64f,j+1.6f,-z-.2f),V(.08f,1.5f,.1f),wood);
                    Part(t,"Sill",V(s*x*.64f,j+.85f,-z-.19f),V(1.35f,.12f,.28f),wood);
                    for(int k=-1;k<=1;k++)Part(t,"Shutter",V(s*(x+.14f),j+1.6f,k*depth*.29f),V(.12f,1.4f,1.1f),slate);
                }
                Part(t,"Raked roof",V(s*x*.5f,h+x*.23f,0),V(x*1.22f,.25f,depth+.85f),roof,true).transform.localRotation=Quaternion.Euler(0,0,-s*25);
                for(int i=0;i<6;i++)Part(t,"Gable",V(0,h+i*x*.075f,s*z),V(width*(1-i/6f),x*.08f,.2f),wood);
                Part(t,"Corner post",V(s*x,h/2,-z-.16f),V(.24f,h,.28f),wood);
            }
            Part(t,"Ridge",V(0,h+x*.47f,0),V(.28f,.26f,depth+1),iron);
            Lamp(t,V(0,2.55f,-z-.34f),new Color(1,.6f,.3f),1.6f);
        }
        // One-time grading pass. Rebuilding props never sculpts the terrain.
        [MenuItem("Subject 22/Grade Courtyard and Church Terraces")]
        internal static void Grade()
        {
            var main=GameObject.Find("Cube (1)").GetComponentInChildren<Terrain>();
            var church=GameObject.Find("BO_Church").transform;
            var second=GameObject.Find("Island2_Church").GetComponentInChildren<Terrain>();
            void Pad(Terrain terrain,Vector3 center,float width,float depth,Quaternion orientation,float blend){
                var data=terrain.terrainData;
                Undo.RegisterCompleteObjectUndo(data,"Grade terrace");
                var origin=terrain.transform.position;
                int n=data.heightmapResolution;
                var heights=data.GetHeights(0,0,n,n);
                float normalized=(center.y-origin.y)/data.size.y;
                var inv=Quaternion.Inverse(orientation);
                for(int z=0;z<n;z++)for(int x=0;x<n;x++){
                    var p=origin+V(x*data.size.x/(n-1),0,z*data.size.z/(n-1));
                    var d=inv*(p-center);
                    float edge=Mathf.Max(Mathf.Abs(d.x)-width,Mathf.Abs(d.z)-depth);
                    if(edge>=blend)continue;
                    heights[z,x]=Mathf.Lerp(normalized,heights[z,x],Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/blend)));
                }
                data.SetHeights(0,0,heights);terrain.Flush();EditorUtility.SetDirty(data);
                Debug.Log("Terrace height "+(terrain.SampleHeight(center)+origin.y)+" target "+center.y);
            }
            Pad(main,V(31,103.42f,-27),10,9,Quaternion.identity,3);
            Pad(main,V(31,103.42f,-16),4,2.5f,Quaternion.identity,2);
            Pad(main,V(19,103.42f,-30),5.2f,5,Quaternion.identity,2);
            Pad(second,church.position,5.1f,7.9f,church.rotation,2);
        }
        static void Town()
        {
            var town=Site("Town Courtyard");
            // The original courtyard marker sits high on a cliff. Use the graded terrace
            // between the clock house, workshop and freight yard for a walkable footprint.
            var ground=GameObject.Find("Cube (1)").GetComponentInChildren<Terrain>();
            float Height(Vector3 p)=>ground.SampleHeight(p)+ground.transform.position.y;
            town.position=V(31,103.46f,-27);
            town.rotation=Quaternion.identity;
            GameObject.Find("BO_Town Courtyard").transform.position=town.position;
            GameObject.Find("BO_Act I Supply Box").transform.position=town.TransformPoint(V(-4,.06f,-4));
            GameObject.Find("BO_ENEMY Mutated Dog (Act I)").transform.position=town.TransformPoint(V(1,.06f,-4));
            Part(town,"Paving",V(0,-.45f,0),V(18,1,16),slate,true);
            for(int i=-3;i<=3;i++)Part(town,"Paver seam",V(i*2,.052f,0),V(.035f,.012f,16),iron);
            foreach(int s in new[]{-1,1}){
                var house=Node(town,"Terrace house",V(s*6.25f,.07f,3),s*90);
                House(house,6,5,s==1?3.5f:6.2f,plaster,s==1?rust:slate);
                for(int j=0;j<2;j++)Part(town,"Bench",V(3*s,.48f,-3+j*5),V(.58f,.85f,2.1f),wood,true);
            }
            var silent=Site("Silent Building (2 floors, clock)");
            House(silent,9,7,6.4f,plaster,slate);
            Part(silent,"Clock face",V(0,5,-3.7f),V(1.6f,.09f,1.6f),brass,false,PrimitiveType.Cylinder).transform.localRotation=Quaternion.Euler(90,0,0);
            Beam(silent,V(0,5,-3.82f),V(.4f,5.3f,-3.82f),.08f,iron);
            Beam(silent,V(0,5,-3.82f),V(-.2f,4.4f,-3.82f),.06f,iron);
            Part(silent,"Upper floor",V(-.85f,3.15f,0),V(7.1f,.15f,6.8f),wood,true);
            Part(silent,"Landing",V(3.55f,3.15f,2.65f),V(1.7f,.15f,1.5f),wood,true);
            for(int i=0;i<15;i++)Part(silent,"Stair",V(3.55f,.15f+i*.21f,-2.55f+i*.31f),V(1.55f,.22f,.33f),wood,true);
            House(Site("Workshop (Act VII, spare lens)"),8,7,3.7f,wood,rust);
            var tower=Site("Watchtower (Campsite 4, Morse rail)");
            foreach(int s in new[]{-1,1})foreach(int k in new[]{-1,1}){
                Part(tower,"Tower leg",V(1.55f*s,6,1.55f*k),V(.27f,14,.27f),wood,true);
                for(int j=0;j<3;j++)Beam(tower,V(1.55f*s,j*4,1.55f*k),V(-1.55f*s,j*4+4,1.55f*k),.13f,iron);
            }
            Part(tower,"Gallery",V(0,12,0),V(4.7f,.24f,4.7f),wood,true);
            Part(tower,"Canopy",V(0,15,0),V(5,.25f,5),rust,true);
            for(int i=0;i<4;i++) {
                var side=Node(tower,"Gallery rail",Vector3.zero,i*90);
                Part(side,"Guard",V(0,12.7f,2.2f),V(4.5f,1.14f,.13f),wood,true);
                Part(side,"Eave post",V(2.15f,13.5f,2.15f),V(.13f,3,.13f),wood,true);
            }
            var up=Node(tower,"Gallery arrival",V(0,12.23f,.7f));
            var down=Node(tower,"Ground arrival",V(0,.15f,-2.7f),180);
            Door(tower,V(0,0,-1.6f),0,up,"Climb tower");
            var ladder=Part(tower,"Return ladder",V(0,13.2f,-1.85f),V(.72f,2,.15f),brass,true).AddComponent<IslandPassage>();
            ladder.landing=down;ladder.actionText="Descend tower";
            var yard=Site("Freight Yard (Act VII)");
            for(int j=0;j<5;j++){
                var c=Node(yard,"Freight container",V((j%3-1)*4,0,j<3?5:-4),j*3);
                Part(c,"Container",V(0,1.3f,0),V(2.6f,2.6f,6),j%2==0?rust:slate,true);
                for(int k=0;k<13;k++)foreach(int s in new[]{-1,1})Part(c,"Rib",V(s*1.31f,1.3f,k*.46f-2.76f),V(.08f,2.5f,.1f),iron);
                for(int s=-1;s<=1;s+=2)Part(c,"Latch",V(s*.6f,1.3f,-3.04f),V(.08f,2.4f,.08f),brass);
            }
            var play=Site("Playground");
            play.position=V(town.position.x,Height(town.position+Vector3.forward*11),town.position.z+11);
            play.rotation=Quaternion.identity;
            foreach(int s in new[]{-1,1}){
                foreach(int k in new[]{-1,1})Beam(play,V(2.5f*s,0,k*1.3f),V(2.5f*s,3,0),.15f,rust);
                Part(play,"Swing",V(s,.65f,0),V(.95f,.1f,.48f),wood);
                foreach(int k in new[]{-1,1})Beam(play,V(s+.4f*k,.65f,0),V(s+.4f*k,3,0),.035f,iron);
            }
            Beam(play,V(-2.6f,3,0),V(2.6f,3,0),.17f,rust);
        }
        internal static void DressCourtyard()
        {
            world=GameObject.Find(Root).transform;
            var town=world.Find("Town Courtyard");
            if(town.Find("Old market"))return;
            LoadPalette();
            var market=Node(town,"Old market",Vector3.zero);
            foreach(var house in town.Cast<Transform>().Where(t=>t.name=="Terrace house").ToArray())
            {
                var front=Node(house,"Shopfront",V(0,0,-2.65f));
                bool west=house.localPosition.x<0;
                Part(front,"Enamel sign",V(0,3.05f,-.14f),V(3.4f,.56f,.15f),west?slate:rust);
                Text(front,west?"POST   /   22":"PROVISIONS",V(0,3.06f,-.225f));
                for(int i=0;i<9;i++)
                    Part(front,"Weathered canvas",V((i-4)*.36f,2.68f,-.65f),V(.36f,.075f,1.15f),i%2==0?plaster:(west?fir:rust))
                        .transform.localRotation=Quaternion.Euler(-12,0,0);
                foreach(int side in new[]{-1,1}){
                    Beam(front,V(side*1.52f,2.04f,0),V(side*1.52f,2.51f,-1.16f),.065f,iron);
                    for(int i=0;i<2;i++)
                        Part(front,"Boarded window",V(side*1.92f,1.34f+i*.46f,-.13f),V(1.5f,.17f,.08f),wood)
                            .transform.localRotation=Quaternion.Euler(0,0,side*(i==0?14:-7));
                }
                var shelf=Node(house,"Empty shelving",V(0,0,2.02f));
                for(int i=0;i<4;i++)Part(shelf,"Shelf",V(0,.42f+i*.5f,0),V(4,.09f,.54f),wood);
                foreach(int side in new[]{-1,1})Part(shelf,"Support",V(side*1.93f,1,0),V(.1f,2,.56f),iron);
                Part(house,"Counter",V(1.7f,.53f,.05f),V(2.1f,1,.65f),wood,true);
                Part(house,"Countertop",V(1.7f,1.05f,.05f),V(2.22f,.085f,.8f),plaster);
            }
            foreach(var bench in town.Cast<Transform>().Where(t=>t.name=="Bench").ToArray()){
                // Move the original solid seat out of the shop entrance.
                var p=bench.localPosition;
                p.z=p.z>0?-.35f:-5.8f;
                bench.localPosition=V(Mathf.Sign(p.x)*5.7f,.29f,p.z);
                bench.localScale=V(.52f,.44f,1.75f);
                var back=Node(market,"Slatted bench",bench.localPosition,p.x<0?180:0);
                foreach(int end in new[]{-1,1})Part(back,"Bracket",V(.24f,.28f,end*.68f),V(.07f,.97f,.08f),iron);
                for(int i=0;i<2;i++)Part(back,"Backrest",V(.24f,.47f+i*.22f,0),V(.08f,.16f,1.8f),wood);
            }
            foreach(int side in new[]{-1,1}){
                var pole=Node(market,"Street light",V(side*7.45f,.05f,-6.6f),side<0?180:0);
                Part(pole,"Column",V(0,1.95f,0),V(.15f,3.9f,.15f),iron,true);
                Beam(pole,V(0,3.85f,0),V(-1,3.85f,0),.12f,iron);
                Beam(pole,V(0,3.15f,0),V(-.72f,3.85f,0),.075f,brass);
                Part(pole,"Shade",V(-1,3.72f,0),V(.61f,.14f,.54f),slate);
                Lamp(pole,V(-1,3.48f,0),new Color(1,.63f,.3f),3);
            }
        }

        internal static void AddUnderstory()
        {
            world=GameObject.Find(Root).transform;
            if(world.Find("Understory"))return;
            LoadPalette();
            var cover=Node(world,"Understory",Vector3.zero);
            var town=world.Find("Town Courtyard");
            var terrain=GameObject.Find("Cube (1)").GetComponentInChildren<Terrain>();
            var rng=new System.Random(227);
            void Tuft(Vector3 p,float height){
                var t=Node(cover,"Wild sedge",p,rng.Next(360));
                for(int k=0;k<5;k++){
                    float h=height*rng.Next(65,120)/100f;
                    var axis=Quaternion.Euler(0,k*72,0)*Quaternion.Euler(0,0,25+k*6);
                    var leaf=Part(t,"Blade",axis*U*(h*.38f),V(.11f,h,.055f),k%2==0?moss:fir);
                    leaf.transform.localRotation=axis;
                }
            }
            foreach(int s in new[]{-1,1}){
                for(int i=0;i<8;i++)
                    Tuft(town.TransformPoint(V(s*(8.18f+.06f*(i%3)),.065f,-6.9f+i*.79f)),.4f+i*.04f);
                for(int k=0;k<7;k++){
                    var p=town.TransformPoint(V(s*(4.3f+.55f*k),.06f,6.67f));
                    Part(cover,"Low scrub",p+U*.21f,V(.91f,.54f,.78f),k%3==0?fir:moss,false,PrimitiveType.Sphere);
                    Tuft(p+Vector3.back*.39f,.45f);
                }
            }
            var forest=world.Find("Woods (dead conifers)");
            foreach(Transform tree in forest){
                if(tree.name!="Wind pine")continue;
                var p=tree.position+V(.69f,0,.46f);
                float y=terrain.SampleHeight(p)+terrain.transform.position.y;
                if(Mathf.Abs(y-tree.position.y)>.65f)continue;
                p.y=y;
                Tuft(p,.72f);
                Part(cover,"Lichen stone",p+Vector3.left*.42f,V(.86f,.36f,.58f),rock,false,PrimitiveType.Sphere);
            }
        }

        internal static void CampGenerator()
        {
            world=GameObject.Find(Root).transform;
            const string name="Generator (wire + Rusty Sword)";
            if(world.Find(name))return;
            LoadPalette();
            var station=Site(name);
            Part(station,"Raised plinth",V(0,-.24f,0),V(2.35f,.68f,1.65f),rock,true);
            Part(station,"Engine housing",V(0,.68f,0),V(1.8f,1.08f,1.03f),rust,true);
            Part(station,"Weather hood",V(0,1.27f,0),V(2.03f,.13f,1.24f),brass,true);
            foreach(int side in new[]{-1,1}){
                foreach(int end in new[]{-1,1})Part(station,"Frame",V(side*.93f,.7f,end*.54f),V(.09f,1.28f,.09f),iron);
                Part(station,"Skid",V(0,.16f,side*.55f),V(2.2f,.14f,.14f),iron);
            }
            Part(station,"Radiator",V(-.37f,.7f,-.536f),V(.87f,.75f,.06f),dark);
            for(int i=0;i<8;i++)Part(station,"Vent",V(-.37f,.39f+i*.089f,-.59f),V(.87f,.035f,.095f),slate);
            Part(station,"Instrument panel",V(.47f,.71f,-.55f),V(.67f,.68f,.08f),iron);
            for(int i=0;i<3;i++)Part(station,"Dial",V(.28f+i*.18f,.87f,-.61f),V(.14f,.035f,.14f),plaster,false,PrimitiveType.Cylinder).transform.localRotation=Quaternion.Euler(90,0,0);
            Part(station,"Switch",V(.5f,.58f,-.63f),V(.23f,.11f,.08f),brass);
            Part(station,"Exhaust",V(-.68f,1.61f,.3f),V(.15f,.37f,.15f),iron,false,PrimitiveType.Cylinder);
            Part(station,"Rain cap",V(-.68f,1.99f,.3f),V(.24f,.06f,.24f),dark);
        }

        internal static void MarketDog()
        {
            world=GameObject.Find(Root).transform;
            if(world.Find("ENEMY Mutated Dog (Act I)"))return;
            LoadPalette();
            var dog=Site("ENEMY Mutated Dog (Act I)");
            dog.rotation=Quaternion.Euler(0,-121,0);
            var body=Node(dog,"Stray hound",Vector3.zero);
            void Fur(string name,Vector3 p,Vector3 size,Material mat,float tilt=0){
                Part(body,name,p,size,mat,false,PrimitiveType.Sphere).transform.localRotation=Quaternion.Euler(tilt,0,0);
            }
            Fur("Rib cage",V(0,.71f,.12f),V(.43f,.5f,.82f),wood);
            Fur("Flank",V(0,.71f,-.3f),V(.37f,.37f,.69f),wood);
            Fur("Saddle",V(0,.84f,-.08f),V(.4f,.28f,.98f),iron);
            Fur("Ruff",V(0,.88f,.43f),V(.47f,.63f,.46f),iron,26);
            Fur("Chest",V(0,.72f,.48f),V(.29f,.44f,.26f),plaster,17);
            Fur("Head",V(0,1.1f,.64f),V(.41f,.39f,.45f),wood);
            Fur("Muzzle",V(0,1.03f,.86f),V(.245f,.183f,.36f),plaster);
            Fur("Nose",V(0,1.075f,1.015f),V(.18f,.11f,.1f),dark);
            foreach(int side in new[]{-1,1}){
                float x=side*.155f;
                Fur("Ear",V(x,1.29f,.55f),V(.145f,.33f,.15f),dark,-22);
                Fur("Eye",V(side*.133f,1.14f,.793f),V(.06f,.05f,.052f),glass);
                Fur("Shoulder",V(x,.62f,.295f),V(.19f,.46f,.23f),wood);
                Fur("Haunch",V(x,.595f,-.428f),V(.245f,.5f,.33f),wood,15);
                float z=.36f+side*.1f;
                Beam(body,V(x,.56f,.32f),V(x,.09f,z),.105f,wood);
                Beam(body,V(x,.47f,-.36f),V(x,.24f,-.615f),.12f,wood);
                Beam(body,V(x,.24f,-.615f),V(x,.08f,-.56f),.09f,iron);
                foreach(float foot in new[]{z,-.56f})Fur("Paw",V(x,.071f,foot+.05f),V(.147f,.14f,.215f),dark);
            }
            Beam(body,V(0,.76f,-.55f),V(0,.61f,-.87f),.125f,wood);
            Beam(body,V(0,.61f,-.87f),V(.095f,.38f,-1.04f),.1f,iron);
        }

        static void Wilderness()
        {
            var forest=Site("Woods (dead conifers)");
            var terrain=GameObject.Find("Cube (1)").GetComponentInChildren<Terrain>();
            var rng=new System.Random(317);
            for(int i=0;i<72;i++){
                float x=(float)rng.NextDouble()*36-18,z=(float)rng.NextDouble()*39-19;
                if(Mathf.Abs(x)<2.3f || Mathf.Abs(z)<1.8f)continue;
                var p=forest.TransformPoint(V(x,0,z));p.y=terrain.SampleHeight(p)+terrain.transform.position.y;
                if(Physics.Raycast(p+U*2,Vector3.down,out var groundHit,4) && groundHit.normal.y<.58f)continue;
                var tree=Node(forest,"Wind pine",forest.InverseTransformPoint(p),rng.Next(360));
                float h=rng.Next(40,95)/10f;
                Part(tree,"Trunk",U*(h/2-.4f),V(.33f,h/2+.4f,.33f),wood,true,PrimitiveType.Cylinder);
                for(int j=0;j<5;j++){
                    float a=j*2.4f;
                    Beam(tree,U*h*(.37f+j*.12f),V(Mathf.Cos(a)*1.25f,h*(.46f+j*.12f),Mathf.Sin(a)*1.25f),.1f,wood);
                    if(i%3!=0 && j<3)Part(tree,"Crown",U*h*(.55f+j*.19f),V(3.1f-j*.8f,h*.46f,2.9f-j*.76f),i%2==0?fir:moss,false,PrimitiveType.Sphere);
                }
            }
            var camp=Site("Abandoned Camp");
            foreach(int s in new[]{-1,1}){
                var tent=Node(camp,"Canvas ridge tent",V(s*3,0,1),s*25);
                foreach(int k in new[]{-1,1})Part(tent,"Canvas",V(.72f*k,1,0),V(.08f,2.5f,3.5f),moss,true).transform.localRotation=Quaternion.Euler(0,0,k*36);
                Beam(tent,V(0,2,-2),V(0,2,2),.11f,wood);
            }
            for(int i=0;i<10;i++)Part(camp,"Fire ring",V(Mathf.Sin(i*.628f),.12f,Mathf.Cos(i*.628f)),V(.63f,.32f,.54f),rock,false,PrimitiveType.Sphere);
            var shelter=Site("Rock Shelter (Campsite 2)");
            foreach(int s in new[]{-1,1})Part(shelter,"Stone",V(s*3.4f,1.2f,0),V(3,5,7),rock,false,PrimitiveType.Sphere);
            Part(shelter,"Rock shelf",V(0,3.45f,0),V(10,1.8f,8),slate,false,PrimitiveType.Sphere);
            Lamp(shelter,V(-1.3f,1,1),new Color(1,.52f,.18f));
        }
        static void Church()
        {
            var t=Site("Church");House(t,8,13,5.8f,plaster,slate);
            Part(t,"Belfry",V(0,8,-4.5f),V(3,4,3),plaster,true);
            for(int i=0;i<9;i++)Part(t,"Steeple",V(0,10+i*.38f,-4.5f),V(3.65f-i*.4f,.41f,3.65f-i*.4f),slate);
            Part(t,"Finial",V(0,13.85f,-4.5f),V(.14f,1.9f,.14f),brass);
            Part(t,"Crossbar",V(0,14.1f,-4.5f),V(1.05f,.14f,.14f),brass);
            for(int j=0;j<5;j++)foreach(int s in new[]{-1,1})Part(t,"Pew",V(2.25f*s,.39f,-3+j*1.5f),V(2.4f,.78f,.45f),wood,true);
            var graves=Site("Graveyard");
            for(int j=0;j<12;j++)Part(graves,"Headstone",V((j%4-1.5f)*1.7f,.48f,(j/4-1)*2),V(.72f,1.08f,.23f),j%3==0?slate:rock,true).transform.localRotation=Quaternion.Euler(0,j*2,j%3*4-4);
            var steps=Site("Church Stairs (2 short flights)");
            for(int i=0;i<10;i++)Part(steps,"Stone tread",V(0,.1f*i-.1f,i*.48f-2.2f),V(3.8f,.2f+i*.2f,.5f),rock,true);
            var landing=Site("Church Lookout (sees Island 3)");
            Part(landing,"Lookout deck",Vector3.zero,V(4,.18f,3),wood,true);
            var depot=Site("Depot (beacon, binoculars, supply crate)");
            depot.Rotate(0,180,0); House(depot,6,5,3.5f,iron,rust);
        }
    }
}

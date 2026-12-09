using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Items;
using Subject22.UI;
using Subject22.Settings;

namespace Subject22.Player
{
    [RequireComponent(typeof(Inventory),typeof(PlayerStamina),typeof(FirstPersonController))]
    public sealed class Survivor : MonoBehaviour
    {
        public int Level { get; private set; } = 1;
        public float Max => MaxFor(Level);
        // GDD 3.3: max health and stamina for levels 1-7 (+20 a level, +40 at level 4, 250 at the top).
        static readonly float[] MaxByLevel = { 100, 120, 140, 180, 200, 220, 250 };
        public static float MaxFor(int level) => MaxByLevel[Mathf.Clamp(level, 1, MaxByLevel.Length) - 1];
        public float Health { get; private set; } = 100;
        public bool Recovering { get; private set; }
        public Transform Respawn { get; set; }
        public event System.Action Recovered;
        /// <summary>Health lost (after it's taken off). F5 hit reactions listen.</summary>
        public event System.Action<float> Damaged;
        /// <summary>Health reached 0. With <see cref="HoldOnDeath"/> the player stays down until <see cref="Revive"/>.</summary>
        public event System.Action Died;
        /// <summary>Set by the death screen (F5): dying waits for it to call <see cref="Revive"/>.</summary>
        public bool HoldOnDeath { get; set; }
        public bool Dead { get; private set; }
        Inventory bag;
        FirstPersonController motor;
        PlayerStamina stamina;
        float hitUntil;
        bool reviving;

        void Awake()
        {
            bag=GetComponent<Inventory>();
            motor=GetComponent<FirstPersonController>();
            stamina=GetComponent<PlayerStamina>();
            bag.Consumed+=Heal;
        }
        void OnDestroy(){ if(bag)bag.Consumed-=Heal; }
        void Heal(ItemDefinition item) => Health=Mathf.Min(Max,Health+item.HealthRestore);
        public void SetLevel(int level,float hp=float.PositiveInfinity)
        {
            Level=Mathf.Clamp(level,1,MaxByLevel.Length);
            Health=Mathf.Clamp(hp,1,Max);
            stamina.SetMax(Max,true);
        }
        /// <summary>What did the last damage, for the death screen ("You were killed by the hound").</summary>
        public string LastCause { get; private set; } = "";
        /// <param name="cause">Short reason the death screen shows after "because", e.g. "the hound mauled you".</param>
        public void Damage(float loss, string cause=null)
        {
            if(loss<=0 || Recovering || !motor.InputEnabled)return;
            if(!string.IsNullOrEmpty(cause))LastCause=cause;
            Health=Mathf.Max(0,Health-loss);
            hitUntil=Time.time+.3f;
            Damaged?.Invoke(loss);
            if(Health>0)return;
            Recovering=true;
            Dead=true;
            motor.InputEnabled=false;
            Died?.Invoke();
            if(!HoldOnDeath)Revive();
        }
        /// <summary>Wakes the player at <see cref="Respawn"/> (the last camp found, else the bunk) with full health.</summary>
        public void Revive(string message="You woke up in the shelter. Your supplies are safe.")
        {
            if(!Dead||reviving)return;
            reviving=true;
            ScreenUI.FadeThrough(Color.black,.35f,()=>{
                if(Respawn)motor.Teleport(Respawn.position,Respawn.eulerAngles.y);
                SetLevel(Level);
                stamina.SetMax(Max,true);
                motor.InputEnabled=true;
                Recovering=false;
                Dead=false;
                reviving=false;
                Recovered?.Invoke();
                if(!string.IsNullOrEmpty(message))ScreenUI.Hint(message);
            },.5f,.65f);
        }
        void Update()
        {
            var kb=Keyboard.current;
            if(!motor.InputEnabled || kb==null || Cursor.lockState!=CursorLockMode.Locked)return;
            if(GameSettings.Pressed(GameAction.Heal))Use(ItemCategory.Medical);
            if(GameSettings.Pressed(GameAction.Eat))Use(ItemCategory.Food);   // R: F is the light (GDD 3.1)
        }
        void Use(ItemCategory category)
        {
            if(Health>=Max && (category==ItemCategory.Medical || stamina.Current>=stamina.Max)){
                ScreenUI.Hint("Already at full strength.",2);return;
            }
            ItemDefinition chosen=null;
            foreach(var pair in bag.Items)if(pair.Key.Category==category){chosen=pair.Key;break;}
            if(!chosen || !bag.TryConsume(chosen))ScreenUI.Hint(category==ItemCategory.Medical?"No bandages left.":"No rations left.",2);
        }
        void OnGUI()
        {
            if(Time.time<hitUntil){
                var color=GUI.color;
                GUI.color=new Color(.85f,.12f,.07f,.2f);
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
                GUI.color=color;
            }
            // The Tab list is replaced by the inventory wheel (UI/InventoryWheel) when the Player has one.
            if(GetComponent<Subject22.UI.InventoryWheel>())return;
            if(Keyboard.current==null || !GameSettings.Held(GameAction.Inventory))return;
            var rect=new Rect(16,112,246,Mathf.Min(76+bag.Items.Count*23,Screen.height-120));
            GUI.Box(rect,"FIELD PACK     /     LEVEL "+Level);
            float y=rect.y+28;
            foreach(var pair in bag.Items){
                GUI.Label(new Rect(30,y,212,23),pair.Key.DisplayName+"   × "+pair.Value);
                y+=23;
            }
            GUI.Label(new Rect(30,y+5,220,24),"H  Bandage      R  Eat");
        }
    }
}

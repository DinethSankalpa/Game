using System.Linq;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using static Subject22.Story.StoryState;

namespace Subject22.Story
{
    public sealed class ActJourney : MonoBehaviour
    {
        const string Cliff = "act1_cliff_seen", Safe = "act1_hound_safe", Supplies = "act1_supplies",
            Clock = "act1_clock", Signal = "act1_signal", Done = "act1_complete";
        Survivor survivor;
        Inventory bag;
        ItemDefinition battery;
        GameObject dog, crate, clock, radio, bed, batteries, cliff;
        Transform food, ladder, hatch, outside;
        float nextHit;
        public bool Inside { get; set; } = true;

        public void Init(Pickup meal, Transform stairs, Transform lid, Transform exit)
        {
            survivor = GetComponent<Survivor>();
            survivor.Recovered += () => Inside = true;
            bag = GetComponent<Inventory>();
            food = meal.transform;
            ladder = stairs;
            hatch = lid;
            outside = exit;
            dog = GameObject.Find("Stray hound");
            crate = GameObject.Find("BO_Act I Supply Box");
            radio = GameObject.Find("War Radio");
            bed = GameObject.Find("Bunk Bed");
            batteries = GameObject.Find("Battery case");
            cliff = GameObject.Find("Story: Cliff Edge (Act I)");
            var face = GameObject.Find("Clock face");
            if (!dog || !crate || !radio || !bed || !batteries || !cliff || !face ||
                !batteries.TryGetComponent<Pickup>(out var stock))
            {
                Debug.LogWarning("Act I town landmarks unavailable. Opening only.");
                enabled = false;
                return;
            }
            battery = stock.Items.First(x => x.item.name == "Battery").item;
            var ration = meal.Items[0].item;
            var body = dog.AddComponent<BoxCollider>();
            body.center = Vector3.up * .65f;
            body.size = new Vector3(.85f, 1.3f, 1.9f);
            dog.AddComponent<ActStation>().Configure("Stand your ground", 1.25f, () => Has(Cliff) && !Has(Safe), () =>
            {
                Set(Safe);
                dog.SetActive(false);
                survivor.SetLevel(2);
                ScreenUI.Hint("The hound fled. Level 2 reached.");
            });
            if (!crate.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger))
            {
                var box = crate.AddComponent<BoxCollider>();
                box.center = Vector3.up * .4f;
                box.size = new Vector3(1.2f,.8f,.8f);
            }
            crate.AddComponent<ActStation>().Configure("Collect rations", .6f, () => Has(Safe) && !Has(Supplies), () =>
            {
                bag.Add(ration, 2);
                Set(Supplies);
                ScreenUI.Hint("Press F to eat a ration. Check the clock upstairs.");
            });
            // Put the access panel on the inside of the clock tower wall.
            clock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            clock.name = "Clock mechanism";
            clock.transform.SetParent(face.transform.parent, false);
            clock.transform.localPosition = new Vector3(0,4.65f,-3.22f);
            clock.transform.localScale = new Vector3(1.2f,1.2f,.24f);
            clock.GetComponent<Renderer>().sharedMaterial = face.GetComponent<Renderer>().sharedMaterial;
            clock.AddComponent<ActStation>().Configure("Inspect the stopped clock", .6f, () => Has(Supplies) && !Has(Clock), () =>
            {
                Set(Clock);
                ScreenUI.Say("A note behind the clock. Spare radio cells in the church refuge.");
            });
            radio.AddComponent<ActStation>().Configure("Install two batteries", 1, () => Has(Clock) && bag.Has(battery,2) && !Has(Signal), () =>
            {
                if (!bag.Remove(battery,2)) return;
                Set(Signal);
                ScreenUI.Say("...if anyone can hear this, try again at dawn.");
            });
            bed.AddComponent<ActStation>().Configure("Sleep until dawn", 1, () => Has(Signal) && !Has(Done), () =>
            {
                Set(Done);
                survivor.SetLevel(3);
                ScreenUI.Flash(Color.black, 1, 2);
                ScreenUI.Say("Day two. Someone else is out there.");
            });
            BuildPath();
            gameObject.AddComponent<ActCheckpoint>().Init(this, dog, radio.GetComponent<Interactable>());
        }

        void BuildPath()
        {
            var end = cliff.transform.position - Vector3.up * .2f;
            var start = Vector3.Lerp(outside.position, end, .16f);
            start.y = outside.position.y - .2f;
            var path = GameObject.CreatePrimitive(PrimitiveType.Cube);
            path.name = "Lookout walkway";
            path.transform.rotation = Quaternion.LookRotation(end - start);
            path.transform.position = (start + end) / 2 - path.transform.up * .1f;
            path.transform.localScale = new Vector3(3,.2f,Vector3.Distance(start,end));
            path.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Upper floor").GetComponent<Renderer>().sharedMaterial;
        }

        void Update()
        {
            if (!Has(Cliff) || Has(Safe) || survivor.Recovering) return;
            var delta = transform.position - dog.transform.position;
            if (delta.magnitude > 4) return;
            delta.y = 0;
            if (delta.sqrMagnitude > .01f) dog.transform.rotation = Quaternion.LookRotation(delta);
            if (delta.magnitude < 2.1f && Time.time >= nextHit)
            {
                nextHit = Time.time + 2;
                survivor.Damage(15, "the hound mauled you");
                ScreenUI.Hint("Face the hound and hold E to stand your ground.", 2);
            }
        }

        (string, Transform) Objective()
        {
            if (!Has(Act1Bunker.FlagAteFood)) return ("Eat the canned food", food);
            if (!Has(Act1Bunker.FlagRadioTested)) return ("Test the radio", radio.transform);
            if (Has(Done)) return ("Act I complete", null);
            if (Has(Signal)) return ("Sleep in your bunk", bed.transform);
            bool inside = Inside;
            if (Has(Clock) && bag.Has(battery,2))
                return inside ? ("Power the radio", radio.transform) : ("Return to the hatch", outside);
            if (inside || !Has(Act1Bunker.FlagHatchOpened))
                return transform.position.y > ladder.position.y + 1 ? ("Open the hatch", hatch) : ("Climb the ladder", ladder);
            if (!Has(Cliff)) return ("Reach the lookout", cliff.transform);
            if (!Has(Safe)) return ("Face the hound in town", dog.transform);
            if (!Has(Supplies)) return ("Search the supply box", crate.transform);
            if (!Has(Clock)) return ("Inspect the clock upstairs", clock.transform);
            return ("Find cells in Refuge 03", batteries.transform);
        }

        void OnGUI()
        {
            var (task, target) = Objective();
            string guide = "";
            if (target)
            {
                var delta = target.position - transform.position;
                float angle = Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(delta,Vector3.up),Vector3.up);
                string turn = Mathf.Abs(angle) < 15 ? "Ahead" : angle > 0 ? "Right" : "Left";
                guide = $"   {turn}  {delta.magnitude:0} m";
            }
            GUI.Box(new Rect(Screen.width - 310,14,300,48), "ACT I    /    F5 Save    F9 Load\n" + task + guide);
        }
    }
}

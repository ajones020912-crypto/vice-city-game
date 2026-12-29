using System;
using System.Collections.Generic;
using UnityEngine;

// Shop counters, ported from the browser game's SHOP_ITEMS / RESTAURANT_MENUS / openShop (index.html "SHOPS UI"):
// a panel listing what the place sells, each with a price button that greys out when you can't afford it.
// Esc or E closes it. Burger, clothes and gun shops also offer "Rob the register" (Interiors.StartRobbery).
public class Shops : MonoBehaviour
{
    public static Shops Instance { get; private set; }
    public bool Open { get; private set; }
    int openFrame = -1, closeFrame = -1;
    public bool Consumed => Open || closeFrame == Time.frameCount;   // E already used by the shop this frame
    string kind, title;
    Vector2 scroll;
    GUIStyle titleS, cashS, nameS, descS, btnS, btnOff, closeS;
    Texture2D panelTex, rowTex, btnTex, btnOffTex;

    class Item { public string n, d, btn; public int p; public bool locked, stay; public Action f; }

    void Awake() { Instance = this; }

    public void Show(string k, string name)
    {
        kind = k; title = name; Open = true; openFrame = Time.frameCount; scroll = Vector2.zero;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    public void Close() { if (!Open) return; Open = false; closeFrame = Time.frameCount; }

    void Update()
    {
        if (Open && Time.frameCount != openFrame && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown)) { Close(); return; }
        if (Open && Input.GetKeyDown(KeyCode.R) && Interiors.Instance) { Close(); Interiors.Instance.StartRobbery(); }
    }

    static void Heal(float n) => GameState.hp = Mathf.Min(100, GameState.hp + n);

    static readonly Dictionary<string, (string n, int p, int heal)[]> Restaurants = new Dictionary<string, (string, int, int)[]>
    {
        ["palmgrill"] = new[] { ("Paradise Chicken Bowl", 16, 24), ("Coconut Shrimp Basket", 19, 28), ("Island Pork Sandwich", 14, 22), ("Tropical Chicken Wrap", 13, 20), ("Mango Coconut Rice", 8, 12), ("Key Lime Pie", 7, 10) },
        ["oceandiner"] = new[] { ("Ocean Sunrise Pancakes", 12, 20), ("Captain's Breakfast", 16, 25), ("Bayside Belgian Waffle", 11, 18), ("Seaside Chicken Sandwich", 14, 22), ("Diner Patty Melt", 15, 24), ("Strawberry Cheesecake Pancakes", 13, 22) },
        ["havana"] = new[] { ("Havana Cuban Sandwich", 14, 22), ("Calle Ocho Chicken Bowl", 15, 24), ("Cuban Beef Empanadas", 10, 16), ("Mojo Pork Plate", 17, 27), ("Ham and Cheese Croquetas", 9, 14), ("Guava Cream Cheese Pastry", 6, 10), ("Café con Leche", 5, 8) },
        ["bigwave"] = new[] { ("Big Wave Fish Tacos", 16, 25), ("Gulf Coast Shrimp Basket", 19, 30), ("Captain's Seafood Platter", 25, 38), ("Blackened Mahi Sandwich", 17, 27), ("Coconut Crusted Fish", 21, 32), ("Crab Cake Sandwich", 20, 31), ("Old Bay Seasoned Fries", 7, 12) },
        ["sunsetsteak"] = new[] { ("Sunset Ribeye", 32, 48), ("Leonida Sirloin", 25, 40), ("Garlic Butter Filet", 38, 55), ("Steakhouse Chicken", 21, 32), ("Loaded Baked Potato", 8, 13), ("Parmesan Truffle Fries", 10, 16), ("Sunset Chocolate Cake", 9, 14) },
        ["flamingo"] = new[] { ("Flamingo Supreme Pizza", 18, 28), ("Miami Heat Pizza", 19, 29), ("Pink Flamingo Pizza", 16, 25), ("Key West BBQ Chicken Pizza", 19, 29), ("Garlic Parmesan Knots", 8, 13), ("Flamingo Cheese Bread", 9, 14) },
        ["ricos"] = new[] { ("Rico's Carne Asada Tacos", 13, 21), ("Street Corn Chicken Tacos", 12, 20), ("Baja Fish Tacos", 14, 22), ("Leonida Loaded Burrito", 16, 25), ("Birria Quesadilla", 15, 24), ("Loaded Nachos", 12, 19), ("Churro Bites", 7, 11) },
        ["goldenfry"] = new[] { ("Golden Chicken Tenders", 13, 21), ("The Big Fry Basket", 11, 18), ("Buffalo Chicken Fries", 14, 22), ("Philly Cheesesteak Fries", 15, 24), ("Golden Chicken Sandwich", 13, 21), ("Cheese Curds", 8, 13), ("Cinnamon Sugar Funnel Fries", 8, 13) },
        ["baysidebbq"] = new[] { ("Bayside Brisket Plate", 22, 34), ("Slow-Smoked Pulled Pork Sandwich", 15, 24), ("Leonida BBQ Ribs", 24, 36), ("Smoked Chicken Quarter", 17, 27), ("BBQ Mac and Cheese Bowl", 14, 22), ("Sweet Cornbread", 5, 8), ("Southern Peach Cobbler", 8, 13) },
    };
    static readonly Dictionary<string, int> Req = new Dictionary<string, int> { ["pistol"] = 0, ["smg"] = 20, ["shot"] = 50, ["rifle"] = 100 };
    static readonly Dictionary<string, (int price, int ammoPrice, int pack)> Gun = new Dictionary<string, (int, int, int)>
    { ["pistol"] = (250, 60, 36), ["smg"] = (1100, 150, 90), ["shot"] = (1500, 150, 24), ["rifle"] = (3500, 250, 120) };

    List<Item> Items()
    {
        var a = new List<Item>();
        var car = Interiors.Instance ? Interiors.Instance.ServiceCar : null;
        bool carOk = car != null && !car.dead;
        switch (kind)
        {
            case "burger":
                a.Add(new Item { n = "Cheeseburger", p = 10, d = "+25 health", f = () => Heal(25) });
                a.Add(new Item { n = "Mega Meal", p = 25, d = "+60 health", f = () => Heal(60) });
                a.Add(new Item { n = "Neon Soda", p = 4, d = "+5 health", f = () => Heal(5) });
                break;
            case "ammu":
                foreach (var k in new[] { "pistol", "smg", "shot", "rifle" })
                {
                    var w = GameState.WEAP[k]; var g = Gun[k]; bool lk = GameState.rep < Req[k]; string key = k;
                    if (!GameState.owned.Contains(k))
                        a.Add(new Item { n = w.name, p = g.price, locked = lk, d = lk ? "Requires " + Req[k] + " Rep (" + GameState.Tier(Req[k]) + ")" : "Includes " + g.pack + " ammo", f = () => { GameState.owned.Add(key); GameState.ammo[key] += g.pack; GameState.weapon = key; } });
                    else a.Add(new Item { n = w.name + " ammo ×" + g.pack, p = g.ammoPrice, d = "Have " + GameState.ammo[k], f = () => GameState.ammo[key] += g.pack });
                }
                a.Add(new Item { n = "Body armor", p = 300, d = "Armor to 100", f = () => GameState.armor = 100 });
                break;
            case "clothes":
                foreach (var (n, c) in new[] { ("Neon Pink Tee", 0xff6ec7), ("Teal Bomber", 0x20b6a4), ("Sunset Orange", 0xff8a3d), ("Midnight Black", 0x2a2f3a), ("Beach White", 0xf2f2f2), ("Royal Purple", 0x7a4fe0) })
                {
                    int col = c;
                    a.Add(new Item { n = n, p = 40, d = "Shirt · reduces heat", f = () => { GameState.shirt = col; GameState.ClothesChanged?.Invoke(); if (GameState.crime > 0) { GameState.crime = Mathf.Max(0, GameState.crime - 4); GameState.wanted = GameState.StarsFor(GameState.crime); } GameState.Toast("Outfit changed — clothing heat lost", 1800); } });
                }
                a.Add(new Item { n = "Khaki Cargo", p = 30, d = "Pants", f = () => { GameState.pants = 0x8a7a62; GameState.ClothesChanged?.Invoke(); } });
                a.Add(new Item { n = "Dark Denim", p = 30, d = "Pants", f = () => { GameState.pants = 0x26344f; GameState.ClothesChanged?.Invoke(); } });
                a.Add(new Item { n = "White Linen", p = 45, d = "Pants", f = () => { GameState.pants = 0xeae4d6; GameState.ClothesChanged?.Invoke(); } });
                a.Add(new Item { n = "Palm Print Shirt", p = 55, d = "Shirt · reduces heat", f = () => { GameState.shirt = 0x2fb38a; GameState.ClothesChanged?.Invoke(); } });
                // hats and sunglasses (PlayerModel draws them)
                foreach (var (n, k, pr) in new[] { ("Snapback Cap", 1, 35), ("Panama Hat", 2, 60), ("Beanie", 3, 25), ("Bucket Hat", 4, 30) })
                { int kk = k; a.Add(new Item { n = n, p = pr, d = GameState.hat == k ? "Wearing" : "Hat", f = () => { GameState.hat = kk; GameState.ClothesChanged?.Invoke(); } }); }
                foreach (var (n, k, pr) in new[] { ("Aviator Shades", 1, 50), ("Neon Wayfarers", 2, 45) })
                { int kk = k; a.Add(new Item { n = n, p = pr, d = GameState.glasses == k ? "Wearing" : "Sunglasses", f = () => { GameState.glasses = kk; GameState.ClothesChanged?.Invoke(); } }); }
                if (GameState.hat != 0) a.Add(new Item { n = "Take off hat", p = 0, d = "", stay = true, f = () => { GameState.hat = 0; GameState.ClothesChanged?.Invoke(); } });
                if (GameState.glasses != 0) a.Add(new Item { n = "Take off sunglasses", p = 0, d = "", stay = true, f = () => { GameState.glasses = 0; GameState.ClothesChanged?.Invoke(); } });
                // the barber's chair at the back of the store
                foreach (var (n, c) in new[] { ("Barber: Jet Black", 0x15110e), ("Barber: Platinum Blonde", 0xe8dcb5), ("Barber: Copper", 0xa8522a), ("Barber: Neon Pink", 0xff4fa3), ("Barber: Ocean Teal", 0x1fb5b0) })
                { int col = c; a.Add(new Item { n = n, p = 25, d = "Hair colour", f = () => { GameState.hair = col; GameState.ClothesChanged?.Invoke(); } }); }
                break;
            case "safe":
                a.Add(new Item { n = "Save game", p = 0, d = "Write progress to this browser", stay = true, f = () => SaveGame.Save(true) });
                a.Add(new Item { n = "Sleep until morning", p = 0, d = "Restore health, time → 07:00", f = () => { GameState.hp = 100; GameState.clock = 7; GameState.ClearWanted(); GameState.Toast("You slept. Wanted level cleared."); } });
                a.Add(new Item { n = "Take a shower", p = 0, d = "Armor +25", stay = true, f = () => GameState.armor = Mathf.Min(100, GameState.armor + 25) });
                break;
            case "spray":
                a.Add(new Item { n = "Respray and repair vehicle", p = 75, locked = !carOk, d = "Change paint, restore condition and clear wanted level", f = () => { if (!carOk) { GameState.Toast("Park a vehicle outside Pay n Spray first"); return; } Vehicles.Instance.Respray(car); GameState.ClearWanted(); GameState.Toast("Vehicle resprayed · $75 service complete"); } });
                break;
            case "repair":
                a.Add(new Item { n = "Repair vehicle", p = 180, locked = !carOk, d = "Restore the vehicle parked outside", f = () => { if (!carOk) { GameState.Toast("Park a vehicle outside Wrench Works before entering"); return; } Vehicles.Instance.Repair(car); GameState.Toast("Vehicle repaired"); } });
                break;
            case "bar":
                a.Add(new Item { n = "Citrus Bay Cooler", p = 7, d = "Non-alcoholic citrus mocktail · +8 health", f = () => Heal(8) });
                a.Add(new Item { n = "Blue Pelican Fizz", p = 9, d = "Sparkling fruit mocktail · +12 health", f = () => Heal(12) });
                a.Add(new Item { n = "Tropical Sunrise", p = 8, d = "Mango and citrus mocktail · +10 health", f = () => Heal(10) });
                a.Add(new Item { n = "Lounge music", p = 0, d = "Enjoy the venue soundtrack", btn = "Listen", stay = true, f = () => GameState.Toast("The lounge playlist is on") });
                break;
            case "gym":
                a.Add(new Item { n = "Cardio session", p = 10, d = "Short fitness minigame · +3 reputation", f = () => { GameState.AddRep(3); GameState.Toast("Cardio session complete · +3 reputation"); } });
                a.Add(new Item { n = "Strength circuit", p = 15, d = "Training minigame · +5 reputation", f = () => { GameState.AddRep(5); GameState.Toast("Training circuit complete · +5 reputation"); } });
                a.Add(new Item { n = "Recovery station", p = 5, d = "Restore 15 health", f = () => Heal(15) });
                break;
            case "jewelry":
                foreach (var (n, p) in new[] { ("Silver Chain", 85), ("Gold Watch", 220), ("Diamond Studs", 350), ("Ocean Sapphire Ring", 480) })
                {
                    string nm = n;
                    a.Add(new Item { n = n, p = p, d = "Adds this piece to your jewelry collection", locked = GameState.jewelry.Contains(n), f = () => { GameState.jewelry.Add(nm); GameState.Toast(nm + " added to your collection"); } });
                }
                string coll = GameState.jewelry.Count > 0 ? string.Join(" · ", GameState.jewelry) : "";
                a.Add(new Item { n = "View collection", p = 0, d = coll != "" ? coll : "No jewelry owned yet", btn = "View", stay = true, f = () => GameState.Toast(coll != "" ? coll : "Your jewelry collection is empty") });
                break;
            case "pharmacy":
                a.Add(new Item { n = "First-aid kit", p = 45, d = "Adds one kit to your inventory", f = () => { GameState.medkits++; GameState.Toast("First-aid kit added · " + GameState.medkits + " in inventory"); } });
                a.Add(new Item { n = "Use first-aid kit", p = 0, d = "Restore up to 35 health · " + GameState.medkits + " available", locked = GameState.medkits < 1 || GameState.hp >= 100, btn = "Use", f = () => { if (GameState.medkits < 1 || GameState.hp >= 100) return; GameState.medkits--; Heal(35); GameState.Toast("First-aid kit used"); } });
                break;
            case "nightclub":
                a.Add(new Item { n = "Entry", p = 15, d = "Enter The Afterglow music venue", f = () => GameState.Toast("Welcome to The Afterglow") });
                a.Add(new Item { n = "Dance floor session", p = 0, d = "Join the music and earn a little reputation", btn = "Dance", f = () => { float left = danceAt + 120 - Time.time; if (left > 0) { GameState.Toast("You danced recently. Rep available again in " + Mathf.CeilToInt(left) + "s"); return; } danceAt = Time.time; GameState.AddRep(2); GameState.Toast("Dance session complete · +2 reputation"); } });
                break;
            // MORE_INTERIORS_V1 (js/more-interiors.js): bank, hotel, mansion, studio, arcade; plus the police station and hospital rooms
            case "bank":
            {
                int b = BankBalance; string why = Interiors.Instance ? Interiors.Instance.CanHeist() : "Go inside a bank first.";
                a.Add(new Item { n = "Account balance", p = 0, btn = "$" + b.ToString("N0"), stay = true, d = "Hospital and bail fees come out of your pocket, never your account", f = () => GameState.Toast("Balance: $" + b.ToString("N0")) });
                a.Add(new Item { n = "Deposit all cash", p = 0, btn = "Deposit", locked = GameState.cash < 1, d = "Put $" + GameState.cash.ToString("N0") + " into your account", f = () => { GameState.Toast("Deposited $" + GameState.cash.ToString("N0")); BankBalance = b + GameState.cash; GameState.cash = 0; } });
                a.Add(new Item { n = "Withdraw $500", p = 0, btn = "Withdraw", locked = b < 500, d = "Take $500 out", f = () => { BankBalance = b - 500; GameState.cash += 500; } });
                a.Add(new Item { n = "Withdraw everything", p = 0, btn = "Withdraw", locked = b < 1, d = "Take all $" + b.ToString("N0") + " out", f = () => { GameState.cash += b; BankBalance = 0; } });
                a.Add(new Item { n = "Rob the bank", p = 0, btn = why != "" ? "Unavailable" : "Start hold-up", locked = why != "", d = why != "" ? why : "Hold the line for 8 seconds · $2,500+ · at least 4 wanted stars", f = () => Interiors.Instance.StartRobbery() });
                break;
            }
            case "hotel":
                a.Add(new Item { n = "Book a room for the night", p = 80, d = "Sleep until 07:00 · full health · wanted cleared · game saved", f = () => { GameState.hp = 100; GameState.clock = 7; GameState.ClearWanted(); SaveGame.Save(true); GameState.Toast("Good morning from the Ocean Breeze. Game saved."); } });
                a.Add(new Item { n = "Room service", p = 20, d = "Club sandwich and fresh juice · +40 health", f = () => { Heal(40); GameState.Toast("Room service delivered"); } });
                a.Add(new Item { n = "Spa and massage", p = 45, d = "Armor +30 and +1 reputation", f = () => { GameState.armor = Mathf.Min(100, GameState.armor + 30); GameState.AddRep(1); GameState.Toast("You feel brand new"); } });
                a.Add(new Item { n = "Ask the concierge", p = 0, btn = "Ask", stay = true, d = "Local tips", f = () => GameState.Toast(Tips[UnityEngine.Random.Range(0, Tips.Length)], 3400) });
                break;
            case "mansion":
                if (!MansionOwned)
                {
                    bool lk = GameState.rep < 25;
                    a.Add(new Item { n = "Buy Coral Gables Estate", p = 30000, locked = lk, d = lk ? "The owner only sells to someone with 25 reputation" : "Your own mansion: save, sleep, armor and parties", f = () => { MansionOwned = true; GameState.ShowBanner("ESTATE ACQUIRED", "Coral Gables Estate is yours", new Color(.95f, .77f, .43f)); GameState.AddRep(10); } });
                    a.Add(new Item { n = "Look around", p = 0, btn = "Look", stay = true, d = "Two storeys, a fountain and a balcony over the hall", f = () => GameState.Toast("Butler: Take your time. The estate is $30,000.") });
                }
                else
                {
                    a.Add(new Item { n = "Save game", p = 0, d = "Write progress to this browser", stay = true, f = () => SaveGame.Save(true) });
                    a.Add(new Item { n = "Sleep until morning", p = 0, d = "Full health · wanted cleared", f = () => { GameState.hp = 100; GameState.clock = 7; GameState.ClearWanted(); GameState.Toast("You slept like a king. Wanted level cleared."); } });
                    a.Add(new Item { n = "Gear up from the armory", p = 0, d = "Armor to 100", stay = true, f = () => { GameState.armor = 100; GameState.Toast("Armor topped up"); } });
                    a.Add(new Item { n = "Throw a pool party", p = 500, d = "+10 reputation · once every 5 minutes", locked = GameState.time - partyAt < 300, f = () => { partyAt = GameState.time; GameState.AddRep(10); GameState.Toast("The whole city came. +10 reputation", 2600); } });
                }
                break;
            case "studio":
            {
                bool busy = GameState.time - sessionAt < 120;
                a.Add(new Item { n = "Book a session", p = 50, locked = busy, d = "Lay down some vocals · +3 reputation · once every 2 minutes", f = () => { sessionAt = GameState.time; GameState.AddRep(3); GameState.Toast("Session in the can · +3 reputation"); } });
                a.Add(new Item { n = "Cut a single", p = 400, locked = busy, d = "Press it and send it to the radio. It might be a hit (up to $1,500)", f = () => { sessionAt = GameState.time; float r = UnityEngine.Random.value; int pay = r < .25f ? 1500 : r < .6f ? 600 : r < .85f ? 250 : 0; GameState.cash += pay; GameState.AddRep(pay > 0 ? 4 : 1); GameState.Toast(pay >= 1500 ? "Number one! +$1,500" : pay > 0 ? "It charted · +$" + pay : "Nobody played it. Next time.", 2800); } });
                a.Add(new Item { n = "Listen to the playback", p = 0, btn = "Listen", stay = true, d = "Hear the latest mix in the control room", f = () => GameState.Toast("The engineer turns it up. Sounds like a hit.") });
                break;
            }
            case "arcade":
                a.Add(new Item { n = "Play a round", p = 2, d = "Win prize tickets worth up to $10", f = () => { int w = UnityEngine.Random.Range(0, 11); GameState.cash += w; GameState.Toast(w > 0 ? "You won " + w * 10 + " tickets · +$" + w : "Game over. Insert coin."); } });
                a.Add(new Item { n = "Beat the high score", p = 5, locked = GameState.time - scoreAt < 90, d = "+2 reputation if you top the board · once every 90 seconds", f = () => { scoreAt = GameState.time; if (UnityEngine.Random.value < .6f) { GameState.AddRep(2); GameState.Toast("NEW HIGH SCORE · +2 reputation"); } else GameState.Toast("So close. 2nd place."); } });
                a.Add(new Item { n = "Claw machine", p = 3, d = "Grab a prize: maybe a first-aid kit or armor", f = () => { float r = UnityEngine.Random.value; if (r < .2f) { GameState.medkits++; GameState.Toast("You grabbed a first-aid kit!"); } else if (r < .35f) { GameState.armor = Mathf.Min(100, GameState.armor + 15); GameState.Toast("You grabbed a vest patch · armor +15"); } else GameState.Toast("The claw dropped it."); } });
                a.Add(new Item { n = "Snack bar", p = 4, d = "Nachos and a slushie · +8 health", f = () => Heal(8) });
                break;
            case "police":
                a.Add(new Item { n = "Talk to the desk officer", p = 0, btn = "Talk", stay = true, d = "Reception is open. Holding cells stay locked.", f = () => GameState.Toast("Desk officer: Reception is open. Holding cells remain secured.") });
                a.Add(new Item { n = "Pay outstanding fines", p = 250, locked = GameState.wanted == 0 || GameState.wanted > 2, d = GameState.wanted > 2 ? "Too hot for that. Lose the police first." : "Clears 1 or 2 wanted stars", f = () => { GameState.ClearWanted(); GameState.Toast("Fines paid. You're free to go."); } });
                break;
            case "hospital":
                a.Add(new Item { n = "Full medical treatment", p = 150, locked = GameState.hp >= 100, d = "Restore health to 100", f = () => { GameState.hp = 100; GameState.Toast("Treatment complete · health fully restored"); } });
                a.Add(new Item { n = "First-aid kit", p = 45, d = "Add one first-aid kit to your inventory", f = () => { GameState.medkits++; GameState.Toast("First-aid kit added · " + GameState.medkits + " in inventory"); } });
                break;
            case "liquor":
                a.Add(new Item { n = "Bottled water", p = 2, d = "+3 health", f = () => Heal(3) });
                a.Add(new Item { n = "Energy drink", p = 4, d = "+6 health", f = () => Heal(6) });
                break;
            default:
                if (Restaurants.TryGetValue(kind, out var menu))
                    foreach (var (n, p, heal) in menu) { int h = heal; a.Add(new Item { n = n, p = p, d = "Signature house dish · +" + heal + " health", f = () => Heal(h) }); }
                break;
        }
        if (kind == "burger" || kind == "clothes" || kind == "ammu")
        {
            string reason = Interiors.Instance ? Interiors.Instance.CanRob() : "Enter a store first.";
            a.Add(new Item { n = "Rob the register", p = 0, btn = reason != "" ? "Unavailable" : "Start hold-up", locked = reason != "", d = reason != "" ? reason : "Stay at the counter for 3 seconds; at least 3 wanted stars.", f = () => Interiors.Instance.StartRobbery() });
        }
        return a;
    }
    static float danceAt = -1e9f;
    static float partyAt = -1e9f, sessionAt = -1e9f, scoreAt = -1e9f;
    static readonly string[] Tips = { "Banks keep the vault open till late, if you are asking.", "The arcade by the bay has a new high score to beat.", "Neon Wave Studios is looking for new voices.", "The estate in Coral Gables is for sale, they say." };
    // bank account and the estate are kept in their own save slot, like Properties
    public static int BankBalance { get => PlayerPrefs.GetInt("vc_unity_bank_v1", 0); set { PlayerPrefs.SetInt("vc_unity_bank_v1", Mathf.Max(0, value)); PlayerPrefs.Save(); } }
    public static bool MansionOwned { get => PlayerPrefs.GetInt("vc_unity_mansion_v1", 0) == 1; set { PlayerPrefs.SetInt("vc_unity_mansion_v1", value ? 1 : 0); PlayerPrefs.Save(); } }

    static Color C(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }

    void OnGUI()
    {
        if (!Open) return;
        if (titleS == null)
        {
            panelTex = Solid(C("#0b1424f2")); rowTex = Solid(C("#ffffff0f")); btnTex = Solid(C("#ff5fa2")); btnOffTex = Solid(C("#3a4352"));
            titleS = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, normal = { textColor = C("#ff83bd") } };
            cashS = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = C("#9fe8b8") } };
            nameS = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            descS = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = C("#b9c7d3") } };
            btnS = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, normal = { background = btnTex, textColor = Color.white }, hover = { background = btnTex, textColor = Color.white }, active = { background = btnTex, textColor = C("#ffe0ef") } };
            btnOff = new GUIStyle(btnS) { normal = { background = btnOffTex, textColor = C("#8a96a6") }, hover = { background = btnOffTex, textColor = C("#8a96a6") }, active = { background = btnOffTex, textColor = C("#8a96a6") } };
            closeS = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleRight, normal = { textColor = C("#9db3c1") } };
        }
        float W = Screen.width, H = Screen.height, pw = Mathf.Min(560, W - 32), ph = Mathf.Min(520, H - 60);
        var r = new Rect((W - pw) / 2, (H - ph) / 2, pw, ph);
        GUI.DrawTexture(r, panelTex);
        GUI.Label(new Rect(r.x + 20, r.y + 14, pw - 40, 32), Hud.Clean(title ?? kind), titleS);
        GUI.Label(new Rect(r.x + 20, r.y + 48, pw - 40, 20), "Cash: $" + GameState.cash, cashS);
        GUI.Label(new Rect(r.x + 20, r.y + 48, pw - 40, 20), "Esc / E to close", closeS);
        if (GUI.Button(new Rect(r.xMax - 104, r.y + 14, 88, 28), "Leave", btnS)) Close();
        var items = Items();
        float rowH = 58, inner = items.Count * (rowH + 6);
        scroll = GUI.BeginScrollView(new Rect(r.x + 14, r.y + 76, pw - 28, ph - 90), scroll, new Rect(0, 0, pw - 48, inner));
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i]; float y = i * (rowH + 6);
            GUI.DrawTexture(new Rect(0, y, pw - 48, rowH), rowTex);
            GUI.Label(new Rect(10, y + 6, pw - 190, 20), Hud.Clean(it.n), nameS);
            GUI.Label(new Rect(10, y + 26, pw - 190, 30), Hud.Clean(it.d), descS);
            bool can = it.p <= GameState.cash && !it.locked;
            string label = it.btn ?? (it.p > 0 ? "$" + it.p.ToString("N0") : "Use");
            if (GUI.Button(new Rect(pw - 168, y + 13, 112, 32), label, can ? btnS : btnOff) && can)
            {
                GameState.cash -= it.p; it.f();
            }
        }
        GUI.EndScrollView();
    }
}

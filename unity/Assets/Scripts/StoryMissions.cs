using System.Collections.Generic;
using UnityEngine;

// "Tidewater": a seven-mission story chain with its own crew, added to the browser game's missions.
// Marisol Vega runs a small crew out of the Blue Pelican Lounge; Deke drives, Pim handles the electronics; Silas Crane's
// Coral Syndicate owns half the waterfront (Marisol used to keep his books). The lines are generated from the browser
// game's js/story.js so both versions tell the same story. Each mission unlocks the next. Cutscene steps ("cutscene", with the
// scene key in Step.need) play in-engine dialogue (Cutscene.cs). Game coordinates throughout.
public static class StoryMissions
{
    static readonly Color MARISOL = new Color(1f, .45f, .72f), DEKE = new Color(.35f, .9f, 1f), PIM = new Color(.75f, 1f, .45f), CRANE = new Color(.96f, .9f, .78f), YOU = new Color(1f, .86f, .4f);
    static Cutscene.Line M(string t) => new Cutscene.Line { who = "Marisol", text = t, col = MARISOL };
    static Cutscene.Line D(string t) => new Cutscene.Line { who = "Deke", text = t, col = DEKE };
    static Cutscene.Line P(string t) => new Cutscene.Line { who = "Pim", text = t, col = PIM };
    static Cutscene.Line C(string t) => new Cutscene.Line { who = "Silas Crane", text = t, col = CRANE };
    static Cutscene.Line Y(string t) => new Cutscene.Line { who = GameState.charName, text = t, col = YOU };

    public static readonly Dictionary<string, Cutscene.Scene> Scenes = new Dictionary<string, Cutscene.Scene>
    {
        { "s1a", new Cutscene.Scene { actor = "Marisol", lines = new[] {
            M("So you're the one who lost three goddamn cruisers on the causeway last night.|So you're the one who lost three cruisers on the causeway last night."),
            Y("Depends who the hell's asking.|Depends who's asking."),
            M("Marisol Vega. I run a crew out of this lounge. Small, careful, and short one fucking driver.|Marisol Vega. I run a crew out of this lounge. Small, careful, and short one driver."),
            M("There's a pink coupe parked up the block. Bring it to Wrench Works without a scratch, or don't bother coming back.|There's a pink coupe parked up the block. Bring it to Wrench Works without a scratch and we'll talk."),
        } } },
        { "s1b", new Cutscene.Scene { actor = "Deke", lines = new[] {
            D("Huh. Not a scratch. Damn. Marisol said you were good.|Huh. Not a scratch. Marisol said you were good."),
            Y("And you are?"),
            D("Deke. I drive when you can't, and I fix what you break. Which is why you don't break things."),
            D("Come back when you want real work, hotshot."),
        } } },
        { "s2a", new Cutscene.Scene { actor = "Pim", lines = new[] {
            P("Hi. Pim. I do the computer stuff. Touch my laptop and I will end you.|Hi. Pim. I do the computer stuff. Please don't touch my laptop."),
            D("They mean that. Last guy who touched it still can't use his bank card."),
            P("A Coral Syndicate courier carries their ledger every Friday. Tonight he's drinking at The Afterglow."),
            P("Take the prick down, grab the ledger, bring it to the safehouse. He will run.|Take him down, grab the ledger, bring it to the safehouse. He will run."),
        } } },
        { "s2b", new Cutscene.Scene { actor = null, lines = new[] {
            C("You don't know me yet. That's fine. I know you."),
            C("Silas Crane. That ledger you took belongs to the Coral Syndicate. Which means it belongs to me."),
            Y("Finders keepers."),
            C("Ha. Tell Marisol I said hello. She'll know what it means."),
        } } },
        { "s3a", new Cutscene.Scene { actor = "Marisol", lines = new[] {
            Y("Crane called me. He said to say hello."),
            M("...Of course he did. I kept his books for six years. I know exactly where his money sleeps."),
            M("Pim needs twenty quiet minutes inside the Syndicate's cameras. So we make some noise somewhere else."),
            M("Get the police on you, then lose them. Get chased and come back. That's the important part, so don't fuck it up.|Get the police on you, then lose them. Get chased and come back. That's the important part."),
        } } },
        { "s4a", new Cutscene.Scene { actor = "Deke", lines = new[] {
            D("The ledger says the Syndicate moves product through the old docks by the bay."),
            D("Crane keeps muscle down there. Marisol wants them gone before we go anywhere near his vault."),
            D("Clear those assholes out, then meet me back at the shop.|Clear them out, then meet me back at the shop."),
        } } },
        { "s5a", new Cutscene.Scene { actor = "Pim", lines = new[] {
            P("The vault's keypad runs on a cheap processor. I need cash for a better one. Today."),
            P("Any register in town will do. Grab the cash and shake the damn cops off.|Any register in town will do. Grab what's in it and shake the cops off."),
        } } },
        { "s5b", new Cutscene.Scene { actor = "Silas Crane", lines = new[] {
            C("Nice place. Thin walls. You can hear everything from the hallway."),
            Y("You've got some nerve showing up here alone."),
            C("Alone? Look outside. No, don't. It's rude."),
            C("Marisol walked out on me with half my accounts in her head. Now she's sending you to finish the job."),
            C("Here's an offer. Bring me what she's planning, and you walk away rich. Keep going, and you sink with her."),
            Y("I'll think about it."),
            C("No, you won't. That's what worries me. Goodnight."),
        } } },
        { "s6a", new Cutscene.Scene { actor = "Marisol", lines = new[] {
            Y("Crane was at the safehouse. In person. He made me an offer."),
            M("And you're telling me. Good. That's the right answer."),
            M("Golden Hour Jewelers is his front. The real vault is in the back room. Tonight we empty it."),
            P("I'm already in their alarm system. You get ninety seconds before it notices it's been lied to."),
            M("Take the van out front, deal with the guards, grab the cases, and drive it to the marina. Don't stop for anything."),
        } } },
        { "s6b", new Cutscene.Scene { actor = "Deke", lines = new[] {
            D("Syndicate boats just left the harbour. Shit. Crane knows it was us.|Syndicate boats just left the harbour. Crane knows it was us."),
            D("There's a speedboat at the end of the dock. Marisol's waiting out by the keys. Go."),
        } } },
        { "s7a", new Cutscene.Scene { actor = "Pim", lines = new[] {
            P("I wiped their cameras, their phones and, accidentally, their fucking coffee machine.|I wiped their cameras, their phones and, accidentally, their coffee machine."),
            P("Crane's boats are blind out there. Take the speedboat past the point. Marisol has the cases on the other side."),
        } } },
        { "s7b", new Cutscene.Scene { actor = null, lines = new[] {
            M("I can see you from the deck. Every case. You actually did it."),
            Y("You sound surprised."),
            M("I'm never surprised. I'm impressed. There's a difference."),
            C("(cutting in) Marisol. Enjoy it. The sea is very big, and I am very patient."),
            M("Goodbye, Silas. The coast is ours now."),
            M("Welcome to Tidewater."),
        } } },
    };

    static Interiors.Step Cut(string key) => new Interiors.Step { type = "cutscene", need = key, text = "…", pos = new float[] { 0, 0 }, r = 0 };
    static Interiors.Step Go(string text, float x, float z, float r = 6, bool car = false, bool needCar = false, bool boat = false)
        => new Interiors.Step { type = "go", text = text, pos = new[] { x, z }, r = r, car = car, needCar = needCar, boat = boat };
    static Interiors.Step GetCar(string text, string tk, int color, float x, float z, float h)
        => new Interiors.Step { type = "getcar", text = text, tk = tk, color = color, pos = new[] { x, z }, h = h };

    public static readonly Interiors.Mission[] All =
    {
        new Interiors.Mission { id = "s1", title = "Tidewater", giver = new[] { 621f, 55f }, reward = 1500, rep = 10, steps = new[] {
            Cut("s1a"),
            GetCar("Steal the pink coupe parked up the block.", "sports", 0xff3d7f, 600, 80, Mathf.PI),
            Go("Deliver the coupe to Wrench Works without wrecking it.", 330, 300, 7, true, true),
            Cut("s1b") }, done = "Deke's in. Marisol will have more work." },
        new Interiors.Mission { id = "s2", title = "Paper Trail", giver = new[] { 330f, 293f }, reward = 1800, rep = 10, steps = new[] {
            Cut("s2a"),
            Go("Drive to The Afterglow.", 218, -330, 10, true),
            new Interiors.Step { type = "kill", text = "Take down the Syndicate courier before he gets away.", pos = new[] { 226f, -352f } },
            Go("Bring the ledger to the safehouse.", 150, 60, 6),
            Cut("s2b") }, done = "The ledger is full of Syndicate secrets. And Silas Crane knows your name." },
        new Interiors.Mission { id = "s3", title = "Heat Wave", giver = new[] { 150f, 55f }, reward = 2000, rep = 12, steps = new[] {
            Cut("s3a"),
            new Interiors.Step { type = "heatrun", text = "Get a two-star wanted level, then lose the police." },
            Go("Head back to the Blue Pelican Lounge.", 621, 62, 6) }, done = "Pim got everything they needed." },
        new Interiors.Mission { id = "s4", title = "Dock Rats", giver = new[] { 621f, 55f }, reward = 2400, rep = 15, steps = new[] {
            Cut("s4a"),
            Go("Drive to the old docks by the bay.", 600, -420, 12, true),
            new Interiors.Step { type = "gangclear", text = "Clear out Crane's muscle", n = 6 },
            Go("Meet Deke at Wrench Works.", 330, 300, 7) }, done = "The docks are quiet. For now." },
        new Interiors.Mission { id = "s5", title = "Night Shift", giver = new[] { 330f, 293f }, reward = 2600, rep = 12, steps = new[] {
            Cut("s5a"),
            new Interiors.Step { type = "rob", text = "Rob any store register (hold up the cashier)." },
            new Interiors.Step { type = "heatrun", text = "Lose the police." },
            Go("Bring the cash to the safehouse.", 150, 60, 6),
            Cut("s5b") }, done = "Pim has the new chip. Crane has made his offer." },
        new Interiors.Mission { id = "s6", title = "The Coral Vault", giver = new[] { 150f, 55f }, reward = 3500, rep = 18, time = 0, steps = new[] {
            Cut("s6a"),
            GetCar("Take the crew van.", "van", 0x2b3a55, 160, 72, Mathf.PI / 2),
            Go("Drive to Golden Hour Jewelers.", 321, -240, 9, true, true),
            new Interiors.Step { type = "gangclear", text = "Deal with the vault guards", n = 5 },
            Go("Get back in the van and drive to the marina.", 600, -420, 10, true, true),
            Cut("s6b") }, done = "The cases are on the dock." },
        new Interiors.Mission { id = "s7", title = "Low Tide", giver = new[] { 590f, -415f }, reward = 6000, rep = 25, steps = new[] {
            Cut("s7a"),
            GetCar("Get in the speedboat at the end of the dock.", "speedboat", 0xffffff, 600, -500, Mathf.PI),
            Go("Take the boat out past the point.", 1100, -620, 18, true, false, true),
            Go("Meet Marisol by the keys.", 1300, -700, 16, true, false, true),
            Cut("s7b") }, done = "TIDEWATER COMPLETE. The coast is yours." },
    };

    static readonly Dictionary<string, string> Prev = new Dictionary<string, string>
    { { "s2", "s1" }, { "s3", "s2" }, { "s4", "s3" }, { "s5", "s4" }, { "s6", "s5" }, { "s7", "s6" } };

    public static bool Unlocked(string id) => !Prev.TryGetValue(id, out var p) || GameState.missionsDone.Contains(p);
    public static bool IsStory(Interiors.Mission m) => m.id != null && m.id.Length == 2 && m.id[0] == 's' && char.IsDigit(m.id[1]);
}

using System;
using System.IO;
using GTA;
using GTA.Native;

// Social media posts and followers
public class Social : Script
{
    private readonly Random rng = new Random();
    private readonly string[] users = { "@ViceVibes", "@LosSantosTea", "@BlockReport", "@NightRider", "@ShorelineSam" };
    private readonly string[] shots = { "shots popping off rn", "somebody stay safe out here", "heard that from my crib" };
    private readonly string[] wanted = { "cops deep over here", "police chase LIVE", "they on somebody heavy" };
    private readonly string[] escaped = { "bro really got away", "cops lost him lol", "clean escape" };
    private readonly string[] money = { "somebody just got paid", "bag secured", "he running it up" };
    private readonly string[] speed = { "who driving like that", "almost got clipped", "that whip is flying" };

    private int followers, lastMoney = -1, lastWanted, showUntil, nextPost, nextCheck;
    private string user = "", post = "";

    public Social()
    {
        try { followers = int.Parse(File.ReadAllText(SavePath())); } catch { followers = 25; }
        Tick += OnTick;
        Interval = 0;
    }

    private string SavePath() { return Path.Combine(BaseDirectory, "social-followers.txt"); }

    private void OnTick(object sender, EventArgs e)
    {
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists() || me.IsDead) return;

        if (Game.GameTime < showUntil) Draw();

        if (Game.GameTime < nextCheck) return;
        nextCheck = Game.GameTime + 250;

        int cash = Game.Player.Money;
        int stars = Game.Player.WantedLevel;

        if (lastMoney >= 0 && cash - lastMoney >= 500) Post(money, 60);
        else if (stars > lastWanted) Post(wanted, 30);
        else if (stars == 0 && lastWanted > 0) Post(escaped, 45);
        else if (Function.Call<bool>(Hash.IS_PED_SHOOTING, me.Handle)) Post(shots, 15);
        else if (me.IsInVehicle() && me.CurrentVehicle.Speed > 45f) Post(speed, 10);

        lastMoney = cash;
        lastWanted = stars;
    }

    // At most one post every 25 seconds, so it does not spam
    private void Post(string[] lines, int gain)
    {
        if (Game.GameTime < nextPost) return;
        nextPost = Game.GameTime + 25000;
        showUntil = Game.GameTime + 6000;

        user = users[rng.Next(users.Length)];
        post = lines[rng.Next(lines.Length)];
        followers += gain + rng.Next(gain);
        try { File.WriteAllText(SavePath(), followers.ToString()); } catch { }
    }

    private void Draw()
    {
        Function.Call(Hash.DRAW_RECT, 0.115f, 0.19f, 0.19f, 0.1f, 15, 15, 20, 200);
        Text(user, 0.155f, 0.33f);
        Text(post, 0.18f, 0.31f);
        Text(followers + " followers", 0.21f, 0.25f);
    }

    private static void Text(string text, float y, float scale)
    {
        Function.Call(Hash.SET_TEXT_FONT, 4);
        Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, 255, 255, 255, 255);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, 0.027f, y);
    }
}

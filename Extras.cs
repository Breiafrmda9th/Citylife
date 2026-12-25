using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

// Speedometer, night life, and reputation
public class Extras : Script
{
    private readonly List<Ped> hangout = new List<Ped>();
    private readonly HashSet<int> counted = new HashSet<int>();
    private Vector3 hangoutSpot;
    private int rep, lastMoney = -1, nextSecond, nextNight;

    public Extras()
    {
        try { rep = int.Parse(File.ReadAllText(SavePath())); } catch { rep = 0; }
        Tick += OnTick;
        Aborted += (s, e) => ClearHangout();
        Interval = 0;
    }

    private string SavePath() { return Path.Combine(BaseDirectory, "extras-rep.txt"); }

    private int Level { get { return Math.Min(10, rep / 100); } }

    private void OnTick(object sender, EventArgs e)
    {
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists() || me.IsDead) return;

        Speedometer(me);
        Text("REP " + rep + "   LVL " + Level, 0.085f, 0.085f, 0.3f);

        if (Game.GameTime < nextSecond) return;
        nextSecond = Game.GameTime + 1000;
        Reputation(me);
        NightLife(me);
    }

    private void Speedometer(Ped me)
    {
        if (!me.IsInVehicle()) return;
        int mph = (int)(me.CurrentVehicle.Speed * 2.237f);
        Text(mph.ToString(), 0.5f, 0.86f, 0.8f);
        Text("MPH", 0.5f, 0.915f, 0.28f);
    }

    // Gang kills and paid jobs build your name, and your name boosts job pay
    private void Reputation(Ped me)
    {
        int before = rep;
        int money = Game.Player.Money;

        // A jump of $500 to $20,000 in one second is treated as a job
        if (lastMoney >= 0 && money - lastMoney >= 500 && money - lastMoney <= 20000)
        {
            int bonus = (money - lastMoney) * Level / 20;
            rep += 25;
            money += bonus;
            Game.Player.Money = money;
            if (bonus > 0) GTA.UI.Screen.ShowSubtitle("Rep bonus: $" + bonus, 4000);
        }
        lastMoney = money;

        foreach (Ped p in World.GetNearbyPeds(me, 60f))
        {
            if (!p.Exists() || !p.IsDead || counted.Contains(p.Handle)) continue;
            if (!Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, p.Handle, me.Handle, true)) continue;
            counted.Add(p.Handle);
            int type = Function.Call<int>(Hash.GET_PED_TYPE, p.Handle);
            bool gang = (type >= 7 && type <= 19) ||
                        p.Model == new Model("g_m_y_ballaorig_01") ||
                        p.Model == new Model("g_m_y_famca_01");
            if (gang) rep += 10;
        }

        if (rep != before)
        {
            try { File.WriteAllText(SavePath(), rep.ToString()); } catch { }
        }
    }

    // One small hangout after dark, three people at most
    private void NightLife(Ped me)
    {
        int hour = Function.Call<int>(Hash.GET_CLOCK_HOURS);
        bool night = hour >= 21 || hour < 5;

        if (hangout.Count > 0)
        {
            if (!night || me.Position.DistanceTo(hangoutSpot) > 150f)
            {
                ClearHangout();
                nextNight = Game.GameTime + 90000;
            }
            return;
        }
        if (!night || Game.GameTime < nextNight) return;
        nextNight = Game.GameTime + 30000;

        hangoutSpot = World.GetNextPositionOnSidewalk(me.Position.Around(50f));
        var model = new Model("a_f_y_hipster_01");
        if (!model.Request(1000)) return;

        string[] acts = { "WORLD_HUMAN_PARTYING", "WORLD_HUMAN_DRINKING", "WORLD_HUMAN_SMOKING" };
        for (int i = 0; i < acts.Length; i++)
        {
            Ped p = World.CreatePed(model, hangoutSpot + new Vector3(i * 1.2f, 0f, 0f));
            if (p == null) continue;
            hangout.Add(p);
            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, p.Handle, acts[i], 0, true);
        }
        model.MarkAsNoLongerNeeded();
    }

    private void ClearHangout()
    {
        foreach (Ped p in hangout)
            if (p.Exists()) p.MarkAsNoLongerNeeded();
        hangout.Clear();
    }

    private static void Text(string text, float x, float y, float scale)
    {
        Function.Call(Hash.SET_TEXT_FONT, 4);
        Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, 255, 255, 255, 255);
        Function.Call(Hash.SET_TEXT_CENTRE, true);
        Function.Call(Hash.SET_TEXT_OUTLINE);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
    }
}

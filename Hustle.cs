using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

// Gang turf, garage, street races and robberies
public class Hustle : Script
{
    private readonly Vector3[] turf =
        { new Vector3(105f, -1940f, 20f), new Vector3(260f, -1260f, 29f), new Vector3(-180f, -1600f, 34f) };
    private readonly Vector3[] stores =
        { new Vector3(25.7f, -1347f, 29.5f), new Vector3(-48f, -1757f, 29.4f) };
    private readonly Vector3 garage = new Vector3(-25f, -1430f, 30f);
    private readonly Vector3 raceStart = new Vector3(-70f, -1790f, 28f);

    private readonly Blip[] turfBlips = new Blip[3];
    private readonly Blip[] storeBlips = new Blip[2];
    private readonly Blip garageBlip, raceBlip;
    private Blip checkpoint;

    private readonly bool[] owned = new bool[3];
    private int holding, nextPay, raceLeft, aiming, nextRace, nextRob;
    private int checkpointNumber = -1;
    private bool robbing, atGarage;

    public Hustle()
    {
        for (int i = 0; i < 3; i++)
        {
            owned[i] = Load("turf" + i) == "1";
            turfBlips[i] = Marker(turf[i], owned[i] ? BlipColor.Green : BlipColor.White);
        }
        for (int i = 0; i < 2; i++) storeBlips[i] = Marker(stores[i], BlipColor.Yellow);
        garageBlip = Marker(garage, BlipColor.Blue);
        raceBlip = Marker(raceStart, BlipColor.Red);

        Tick += OnTick;
        Aborted += (s, e) =>
        {
            foreach (Blip b in turfBlips) b.Delete();
            foreach (Blip b in storeBlips) b.Delete();
            garageBlip.Delete();
            raceBlip.Delete();
            if (checkpoint != null) checkpoint.Delete();
        };
        Interval = 500;
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return;
        if (me.IsDead) { EndRace(); robbing = false; return; }

        Turf(me);
        Garage(me);
        Race(me);
        Robbery(me);
    }

    // Stay on a white dot for 30 seconds to take it. Owned blocks pay every minute
    private void Turf(Ped me)
    {
        bool standing = false;
        int total = 0;

        for (int i = 0; i < 3; i++)
        {
            if (owned[i]) { total += 150; continue; }
            if (me.IsInVehicle() || me.Position.DistanceTo2D(turf[i]) > 25f) continue;

            standing = true;
            holding += Interval;
            Say("Taking the block: " + (30 - holding / 1000));
            if (holding < 30000) continue;

            owned[i] = true;
            turfBlips[i].Color = BlipColor.Green;
            Save("turf" + i, "1");
            holding = 0;
            Say("This block is yours");
        }
        if (!standing) holding = 0;

        if (Game.GameTime < nextPay) return;
        if (nextPay > 0 && total > 0)
        {
            Game.Player.Money += total;
            Say("Turf money: $" + total);
        }
        nextPay = Game.GameTime + 60000;
    }

    // Stop a car on the blue dot to save it. Walk there to get it back
    private void Garage(Ped me)
    {
        bool near = me.Position.DistanceTo2D(garage) < 5f;
        if (!near) { atGarage = false; return; }
        if (atGarage) return;

        if (me.IsInVehicle())
        {
            if (me.CurrentVehicle.Speed > 1f) return;
            Save("car", me.CurrentVehicle.Model.Hash.ToString());
            Say("Car saved");
        }
        else
        {
            int hash;
            if (!int.TryParse(Load("car"), out hash)) { Say("No car saved yet"); atGarage = true; return; }
            var model = new Model(hash);
            if (!model.Request(1500)) return;
            World.CreateVehicle(model, World.GetNextPositionOnStreet(garage, true));
            model.MarkAsNoLongerNeeded();
            Say("Your car is out front");
        }
        atGarage = true;
    }

    // Drive onto the red dot, then hit five checkpoints in time
    private void Race(Ped me)
    {
        if (checkpointNumber < 0)
        {
            if (Game.GameTime < nextRace || !me.IsInVehicle() || me.Position.DistanceTo2D(raceStart) > 8f) return;
            checkpointNumber = 0;
            raceLeft = 180000;
            NextCheckpoint(me);
            return;
        }

        raceLeft -= Interval;
        if (raceLeft <= 0) { Say("Race lost"); EndRace(); return; }
        Say("Checkpoint " + (checkpointNumber + 1) + "/5   " + raceLeft / 1000 + "s");

        if (!me.IsInVehicle() || me.Position.DistanceTo2D(checkpoint.Position) > 15f) return;
        checkpointNumber++;
        if (checkpointNumber < 5) { NextCheckpoint(me); return; }

        Game.Player.Money += 3000;
        Say("You won $3000");
        EndRace();
    }

    private void NextCheckpoint(Ped me)
    {
        if (checkpoint != null) checkpoint.Delete();
        Vector3 ahead = me.Position + me.ForwardVector * 250f;
        checkpoint = Marker(World.GetNextPositionOnStreet(ahead.Around(100f), true), BlipColor.Red);
        checkpoint.ShowRoute = true;
    }

    private void EndRace()
    {
        if (checkpoint != null) checkpoint.Delete();
        checkpoint = null;
        checkpointNumber = -1;
        nextRace = Game.GameTime + 30000;
    }

    // Aim a gun inside a yellow dot store, then lose the cops to get paid
    private void Robbery(Ped me)
    {
        if (robbing)
        {
            if (Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, Game.Player.Handle, true)) { robbing = false; return; }
            if (Game.Player.WantedLevel > 0) return;
            Game.Player.Money += 4000;
            Say("Got away with $4000");
            robbing = false;
            return;
        }
        if (Game.GameTime < nextRob) return;

        bool inStore = me.Position.DistanceTo(stores[0]) < 7f || me.Position.DistanceTo(stores[1]) < 7f;
        if (!inStore || !Function.Call<bool>(Hash.IS_PLAYER_FREE_AIMING, Game.Player.Handle)) { aiming = 0; return; }

        aiming += Interval;
        Say("Robbing: " + (8 - aiming / 1000));
        if (aiming < 8000) return;

        Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player.Handle, 3, false);
        Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player.Handle, false);
        robbing = true;
        aiming = 0;
        nextRob = Game.GameTime + 600000;
        Say("Lose the cops to keep the money");
    }

    private static Blip Marker(Vector3 at, BlipColor color)
    {
        Blip blip = World.CreateBlip(at);
        blip.Color = color;
        return blip;
    }

    private static void Say(string text) { GTA.UI.Screen.ShowSubtitle(text, 1500); }

    private string PathFor(string name) { return Path.Combine(BaseDirectory, "hustle-" + name + ".txt"); }

    private string Load(string name)
    {
        try { return File.ReadAllText(PathFor(name)); } catch { return ""; }
    }

    private void Save(string name, string value)
    {
        try { File.WriteAllText(PathFor(name), value); } catch { }
    }
}

using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

public class CityLife : Script
{
    private readonly Random rng = new Random();
    private readonly List<Entity> chase = new List<Entity>();
    private readonly List<Entity> meet = new List<Entity>();

    private int nextStreet, nextChase = -1, nextMeet = -1, nextJob = -1;
    private int chaseEnd;
    private Vector3 meetSpot;
    private Blip jobBlip;
    private bool delivering, getaway;
    private int pay;

    public CityLife()
    {
        Tick += OnTick;
        Aborted += (s, e) => { Clear(chase); Clear(meet); ClearBlip(); };
        Interval = 100;
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return;

        int now = Game.GameTime;
        if (nextChase < 0)
        {
            nextChase = now + 60000;
            nextMeet = now + 30000;
            nextJob = now + 45000;
        }

        if (me.IsDead) { ClearBlip(); delivering = false; return; }

        Street(me, now);
        Chase(me, now);
        Meet(me, now);
        Job(me, now);
    }

    // People argue, film you, or square up
    private void Street(Ped me, int now)
    {
        if (now < nextStreet) return;
        nextStreet = now + 12000;

        var calm = new List<Ped>();
        foreach (Ped p in World.GetNearbyPeds(me, 25f))
        {
            if (!p.Exists() || p.IsDead || !p.IsHuman || p.IsInVehicle() || p.IsInCombat) continue;
            if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, p.Handle)) continue;
            calm.Add(p);
        }
        if (calm.Count == 0) return;

        Ped a = calm[rng.Next(calm.Count)];
        int roll = rng.Next(3);

        if (roll == 0)
            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, a.Handle, "WORLD_HUMAN_MOBILE_FILM_SHOCKING", 0, true);
        else if (roll == 1 && calm.Count > 1)
        {
            Ped b = calm[0] == a ? calm[1] : calm[0];
            Function.Call(Hash.TASK_COMBAT_PED, a.Handle, b.Handle, 0, 16);
        }
        else
        {
            // Stands their ground if you start something
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, a.Handle, 46, true);
            Function.Call(Hash.SET_PED_FLEE_ATTRIBUTES, a.Handle, 0, false);
        }
    }

    private void Chase(Ped me, int now)
    {
        if (chase.Count > 0)
        {
            if (now > chaseEnd) { Clear(chase); nextChase = now + 90000; }
            return;
        }
        if (now < nextChase) return;
        nextChase = now + 10000;

        Vector3 spot = World.GetNextPositionOnStreet(me.Position.Around(90f), true);
        Vehicle runner = Car("buffalo", spot);
        Vehicle cop = Car("police", World.GetNextPositionOnStreet(spot.Around(20f), true));
        if (runner != null) chase.Add(runner);
        if (cop != null) chase.Add(cop);
        if (runner == null || cop == null) { Clear(chase); return; }

        Ped crook = Driver(runner, "g_m_y_lost_01");
        Ped officer = Driver(cop, "s_m_y_cop_01");
        if (crook != null) chase.Add(crook);
        if (officer != null) chase.Add(officer);
        if (crook == null || officer == null) { Clear(chase); return; }

        Function.Call(Hash.SET_VEHICLE_SIREN, cop.Handle, true);
        Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, crook.Handle, runner.Handle, 35f, 786468);
        Function.Call(Hash.TASK_VEHICLE_CHASE, officer.Handle, crook.Handle);
        chaseEnd = now + 60000;
    }

    private void Meet(Ped me, int now)
    {
        if (meet.Count > 0)
        {
            if (me.Position.DistanceTo(meetSpot) > 200f) { Clear(meet); nextMeet = now + 120000; }
            return;
        }
        if (now < nextMeet) return;
        nextMeet = now + 20000;

        meetSpot = World.GetNextPositionOnStreet(me.Position.Around(70f), true);
        string[] cars = { "sultan", "banshee", "dominator" };

        for (int i = 0; i < cars.Length; i++)
        {
            Vector3 spot = meetSpot + new Vector3(i * 4f, 0f, 0f);
            Vehicle car = Car(cars[i], spot);
            if (car != null) meet.Add(car);

            Ped p = Person("a_m_y_hipster_01", spot + new Vector3(0f, 3f, 0f));
            if (p == null) continue;
            meet.Add(p);
            Function.Call(Hash.TASK_START_SCENARIO_IN_PLACE, p.Handle, "WORLD_HUMAN_HANG_OUT_STREET", 0, true);
        }
    }

    // Walk into the green dot to take a job, then reach the yellow dot
    private void Job(Ped me, int now)
    {
        if (jobBlip == null)
        {
            if (now < nextJob) return;
            jobBlip = World.CreateBlip(World.GetNextPositionOnStreet(me.Position.Around(120f), true));
            jobBlip.Color = BlipColor.Green;
            GTA.UI.Screen.ShowSubtitle("A side job is on your map (green)", 5000);
            return;
        }

        if (me.Position.DistanceTo2D(jobBlip.Position) > 8f) return;

        if (!delivering)
        {
            getaway = rng.Next(2) == 0;
            Vector3 end = World.GetNextPositionOnStreet(me.Position.Around(600f), true);
            pay = 500 + (int)me.Position.DistanceTo(end) * (getaway ? 4 : 2);
            ClearBlip();
            jobBlip = World.CreateBlip(end);
            jobBlip.Color = BlipColor.Yellow;
            delivering = true;

            if (getaway)
            {
                Function.Call(Hash.SET_PLAYER_WANTED_LEVEL, Game.Player.Handle, 2, false);
                Function.Call(Hash.SET_PLAYER_WANTED_LEVEL_NOW, Game.Player.Handle, false);
            }
            GTA.UI.Screen.ShowSubtitle(getaway ? "Getaway! Get to the yellow dot" : "Deliver to the yellow dot", 5000);
        }
        else
        {
            Game.Player.Money += pay;
            GTA.UI.Screen.ShowSubtitle("Job done: $" + pay, 5000);
            ClearBlip();
            delivering = false;
            nextJob = now + 120000;
        }
    }

    private Vehicle Car(string name, Vector3 spot)
    {
        var model = new Model(name);
        if (!model.Request(1000)) return null;
        Vehicle v = World.CreateVehicle(model, spot);
        model.MarkAsNoLongerNeeded();
        return v;
    }

    private Ped Person(string name, Vector3 spot)
    {
        var model = new Model(name);
        if (!model.Request(1000)) return null;
        Ped p = World.CreatePed(model, spot);
        model.MarkAsNoLongerNeeded();
        return p;
    }

    private Ped Driver(Vehicle car, string name)
    {
        var model = new Model(name);
        if (!model.Request(1000)) return null;
        Ped p = car.CreatePedOnSeat(VehicleSeat.Driver, model);
        model.MarkAsNoLongerNeeded();
        return p;
    }

    private static void Clear(List<Entity> things)
    {
        foreach (Entity thing in things)
            if (thing != null && thing.Exists()) thing.MarkAsNoLongerNeeded();
        things.Clear();
    }

    private void ClearBlip()
    {
        if (jobBlip != null) jobBlip.Delete();
        jobBlip = null;
    }
}

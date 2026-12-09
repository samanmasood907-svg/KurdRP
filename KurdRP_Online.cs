using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

public class KurdRP_Online : Script
{
    private enum ActiveMenu { None, RoleMain, RolePolice, RoleGang, PoliceAction, RobberyPocket, Garage }
    private ActiveMenu currentMenu = ActiveMenu.None;
    private int selectedIndex = 0;
    private bool firstSpawnDone = false;

    private bool amICuffed = false;
    private Ped targetPed = null;
    private int targetCash = 0;
    private List<WeaponHash> targetWeapons = new List<WeaponHash>();
    private List<string> targetWeaponNames = new List<string>();
    private HashSet<int> robbedEntities = new HashSet<int>();

    private Vector3 garagePos = new Vector3(435.5f, -1017.5f, 27.7f);
    private bool inGarageZone = false;

    public KurdRP_Online()
    {
        Tick += OnTick;
        KeyDown += OnKeyDown;
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped player = Game.Player.Character;
        if (player == null || !player.Exists()) return;

        if (!firstSpawnDone && !Game.IsLoading)
        {
            firstSpawnDone = true;
            OpenMenu(ActiveMenu.RoleMain);
        }

        CheckCuffStatus(player);

        float distToGarage = player.Position.DistanceTo(garagePos);
        if (distToGarage < 40.0f)
        {
            World.DrawMarker(MarkerType.VerticalCylinder, garagePos, Vector3.Zero, Vector3.Zero, new Vector3(3.0f, 3.0f, 1.0f), Color.FromArgb(150, 0, 110, 255));
            if (distToGarage < 2.2f && !player.IsInVehicle())
            {
                if (!inGarageZone && currentMenu == ActiveMenu.None)
                {
                    inGarageZone = true;
                    OpenMenu(ActiveMenu.Garage);
                }
            }
            else
            {
                inGarageZone = false;
                if (currentMenu == ActiveMenu.Garage) currentMenu = ActiveMenu.None;
            }
        }

        if (currentMenu != ActiveMenu.None)
        {
            HandleMenuControls();
            DrawKurdMenu();
        }
    }
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F4)
        {
            if (currentMenu == ActiveMenu.PoliceAction || currentMenu == ActiveMenu.RobberyPocket)
                currentMenu = ActiveMenu.None;
            else
                OpenMenu(ActiveMenu.PoliceAction);
        }
        else if (e.KeyCode == Keys.F5)
        {
            if (currentMenu == ActiveMenu.RoleMain || currentMenu == ActiveMenu.RolePolice || currentMenu == ActiveMenu.RoleGang)
                currentMenu = ActiveMenu.None;
            else
                OpenMenu(ActiveMenu.RoleMain);
        }
    }

    private void OpenMenu(ActiveMenu menu)
    {
        currentMenu = menu;
        selectedIndex = 0;
        Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
    }

    private void CheckCuffStatus(Ped player)
    {
        if (Function.Call<bool>(Hash.DECOR_EXIST_ON, player, "Malo_Cuff"))
        {
            bool cuffed = Function.Call<bool>(Hash.DECOR_GET_BOOL, player, "Malo_Cuff");
            if (cuffed && !amICuffed)
            {
                amICuffed = true;
                GTA.UI.Notification.Show("~r~To kalapcha krayt la layan hawrekawa!");
            }
            else if (!cuffed && amICuffed)
            {
                amICuffed = false;
                player.Task.ClearAll();
                GTA.UI.Notification.Show("~g~Kalapchakat krayawa!");
            }
        }

        if (amICuffed)
        {
            Game.DisableControlThisFrame(GTA.Control.Attack);
            Game.DisableControlThisFrame(GTA.Control.Attack2);
            Game.DisableControlThisFrame(GTA.Control.Aim);
            Game.DisableControlThisFrame(GTA.Control.SelectWeapon);
            Game.DisableControlThisFrame(GTA.Control.Enter);
            if (!Function.Call<bool>(Hash.IS_ENTITY_PLAYING_ANIM, player, "mp_arresting", "idle", 3))
            {
                Function.Call(Hash.REQUEST_ANIM_DICT, "mp_arresting");
                player.Task.PlayAnimation("mp_arresting", "idle", 8.0f, -1, AnimationFlags.Loop | AnimationFlags.UpperBodyOnly | AnimationFlags.AllowRotation);
            }
        }
    }

    private void HandleMenuControls()
    {
        int itemCount = GetMenuItems().Count;
        if (itemCount == 0) return;

        if (Game.IsControlJustPressed(GTA.Control.FrontendUp) || Game.IsControlJustPressed(GTA.Control.PhoneUp))
        {
            selectedIndex = (selectedIndex - 1 + itemCount) % itemCount;
            Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }
        else if (Game.IsControlJustPressed(GTA.Control.FrontendDown) || Game.IsControlJustPressed(GTA.Control.PhoneDown))
        {
            selectedIndex = (selectedIndex + 1) % itemCount;
            Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
        }

        if (Game.IsControlJustPressed(GTA.Control.FrontendAccept) || Game.IsControlJustPressed(GTA.Control.Sprint))
        {
            Audio.PlaySoundFrontend("SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            ExecuteMenuAction();
        }

        if (Game.IsControlJustPressed(GTA.Control.FrontendCancel) || Game.IsControlJustPressed(GTA.Control.Jump))
        {
            Audio.PlaySoundFrontend("BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            if (currentMenu == ActiveMenu.RolePolice || currentMenu == ActiveMenu.RoleGang)
                OpenMenu(ActiveMenu.RoleMain);
            else if (currentMenu == ActiveMenu.RobberyPocket)
                OpenMenu(ActiveMenu.PoliceAction);
            else
                currentMenu = ActiveMenu.None;
        }
    }
    private List<string> GetMenuItems()
    {
        switch (currentMenu)
        {
            case ActiveMenu.RoleMain:
                return new List<string> { "1. POLICE", "2. GANG", "3. CIVIL (Hawlati)" };
            case ActiveMenu.RolePolice:
                return new List<string> { "Barewbari Police (Chief)", "Jegri Police (Deputy)", "Afsari Police (Officer)" };
            case ActiveMenu.RoleGang:
                return new List<string> { "Saroki Gang (Boss)", "Jegri Sarok (Underboss)", "Bodyguard" };
            case ActiveMenu.PoliceAction:
                return new List<string> {
                    "1. Kalapcha Krdn (Handcuff)",
                    "2. Dzikrdn / Pshknin (Robbery)",
                    "3. Xstna Naw Sayara (Put in Vehicle)",
                    "4. Henana Darawa la Sayara (Take out Vehicle)"
                };
            case ActiveMenu.RobberyPocket:
                List<string> pocket = new List<string>();
                pocket.Add("1. Para (Cash): $" + targetCash + (targetCash > 0 ? " [Brdra]" : ""));
                for (int i = 0; i < targetWeaponNames.Count; i++)
                {
                    pocket.Add((i + 2) + ". " + targetWeaponNames[i] + " [Peta]");
                }
                return pocket;
            case ActiveMenu.Garage:
                return new List<string> {
                    "1. Baller Armored (Barewbar)",
                    "2. FIB Buffalo (Jegri Police)",
                    "3. Dorado Cruiser (Afsari Police)",
                    "4. Sheriff SUV (Hezi Taybat)"
                };
            default:
                return new List<string>();
        }
    }

    private void ExecuteMenuAction()
    {
        Ped player = Game.Player.Character;

        if (currentMenu == ActiveMenu.RoleMain)
        {
            if (selectedIndex == 0) OpenMenu(ActiveMenu.RolePolice);
            else if (selectedIndex == 1) OpenMenu(ActiveMenu.RoleGang);
            else if (selectedIndex == 2)
            {
                ChangePlayerModel("a_m_y_business_02");
                currentMenu = ActiveMenu.None;
            }
        }
        else if (currentMenu == ActiveMenu.RolePolice)
        {
            string[] models = new string[] { "u_m_m_fibarchitect", "s_m_y_sheriff_01", "s_m_y_cop_01" };
            ChangePlayerModel(models[selectedIndex]);
            currentMenu = ActiveMenu.None;
        }
        else if (currentMenu == ActiveMenu.RoleGang)
        {
            string[] models = new string[] { "ig_bankman", "a_m_m_business_01", "s_m_m_highsec_01" };
            ChangePlayerModel(models[selectedIndex]);
            currentMenu = ActiveMenu.None;
        }
        else if (currentMenu == ActiveMenu.PoliceAction)
        {
            if (selectedIndex == 0) DoHandcuff(player);
            else if (selectedIndex == 1) DoOpenRobbery(player);
            else if (selectedIndex == 2) DoPutInVehicle(player);
            else if (selectedIndex == 3) DoTakeOutVehicle(player);
        }
        else if (currentMenu == ActiveMenu.RobberyPocket)
        {
            if (selectedIndex == 0)
            {
                if (targetCash <= 0)
                    GTA.UI.Notification.Show("~r~Hich parayaki cashi pe niya!");
                else
                {
                    Game.Player.Money += targetCash;
                    GTA.UI.Notification.Show("~g~$" + targetCash + " Cash zyad bu bo naw parakant!");
                    targetCash = 0;
                }
            }
            else
            {
                int wIdx = selectedIndex - 1;
                if (wIdx >= 0 && wIdx < targetWeapons.Count)
                {
                    WeaponHash wh = targetWeapons[wIdx];
                    if (player.Weapons.HasWeapon(wh))
                    {
                        GTA.UI.Notification.Show("~r~Am chakat peshtr peya, natwanit bibayt!");
                    }
                    else
                    {
                        player.Weapons.Give(wh, 120, true, true);
                        if (targetPed != null && targetPed.Exists()) targetPed.Weapons.Remove(wh);
                        GTA.UI.Notification.Show("~g~Chak u (120) fishak zyad bun bo naw ashyakant!");
                        targetWeapons.RemoveAt(wIdx);
                        targetWeaponNames.RemoveAt(wIdx);
                    }
                }
            }
        }
        else if (currentMenu == ActiveMenu.Garage)
        {
            string[] vehModels = new string[] { "baller6", "fbi", "police3", "sheriff2" };
            SpawnPoliceVehicle(player, vehModels[selectedIndex]);
            currentMenu = ActiveMenu.None;
        }
    }
    private void ChangePlayerModel(string modelName)
    {
        Model model = new Model(modelName);
        model.Request(2000);
        if (model.IsInCdImage && model.IsValid)
        {
            Game.Player.ChangeModel(model);
            model.MarkAsNoLongerNeeded();
        }
    }

    private Ped GetClosestPed(Ped player, float radius)
    {
        Ped closest = null;
        float minDist = radius;
        foreach (Ped p in World.GetAllPeds())
        {
            if (p != null && p.Exists() && p != player && !p.IsDead)
            {
                float d = player.Position.DistanceTo(p.Position);
                if (d < minDist)
                {
                    minDist = d;
                    closest = p;
                }
            }
        }
        return closest;
    }

    private void DoHandcuff(Ped player)
    {
        Ped target = GetClosestPed(player, 3.5f);
        if (target == null)
        {
            GTA.UI.Notification.Show("~r~Hich kasik la nzikt niya!");
            return;
        }

        Function.Call(Hash.NETWORK_REQUEST_CONTROL_OF_ENTITY, target);
        bool isTargetCuffed = Function.Call<bool>(Hash.DECOR_GET_BOOL, target, "Malo_Cuff");

        if (!isTargetCuffed)
        {
            Function.Call(Hash.DECOR_SET_BOOL, target, "Malo_Cuff", true);
            Function.Call(Hash.REQUEST_ANIM_DICT, "mp_arresting");
            target.Task.PlayAnimation("mp_arresting", "idle", 8.0f, -1, AnimationFlags.Loop | AnimationFlags.UpperBodyOnly | AnimationFlags.AllowRotation);
            target.BlockPermanentEvents = true;
            GTA.UI.Notification.Show(target.IsPlayer ? "~b~Hawrekaw dastgir kra! (Online Sync)" : "~b~Kasaka kalapcha kra!");
        }
        else
        {
            Function.Call(Hash.DECOR_SET_BOOL, target, "Malo_Cuff", false);
            target.Task.ClearAll();
            target.BlockPermanentEvents = false;
            GTA.UI.Notification.Show("~g~Kalapchaka krayawa!");
        }
    }

    private void DoOpenRobbery(Ped player)
    {
        Ped target = GetClosestPed(player, 3.5f);
        if (target == null)
        {
            GTA.UI.Notification.Show("~r~Zor la kasaka durit, nzik bba bo pshknin!");
            return;
        }

        bool isTargetCuffed = Function.Call<bool>(Hash.DECOR_GET_BOOL, target, "Malo_Cuff");
        if (!isTargetCuffed && !target.IsDead)
        {
            GTA.UI.Notification.Show("~r~Sarata dabet kasaka kalapcha bkayt inja dzi le bkayt!");
            return;
        }

        targetPed = target;
        targetWeapons.Clear();
        targetWeaponNames.Clear();

        if (robbedEntities.Contains(target.Handle))
        {
            GTA.UI.Notification.Show("~y~Am shtat peshtr brduwa!");
            targetCash = 0;
        }
        else
        {
            robbedEntities.Add(target.Handle);
            targetCash = target.Money > 0 ? target.Money : new Random().Next(150, 1200);
            target.Money = 0;
        }

        Dictionary<WeaponHash, string> checkList = new Dictionary<WeaponHash, string>
        {
            { WeaponHash.Pistol, "Pistol" },
            { WeaponHash.CombatPistol, "Combat Pistol" },
            { WeaponHash.HeavyPistol, "Heavy Pistol" },
            { WeaponHash.APPistol, "AP Pistol" },
            { WeaponHash.MicroSMG, "Micro SMG" },
            { WeaponHash.SMG, "SMG" },
            { WeaponHash.PumpShotgun, "Pump Shotgun" },
            { WeaponHash.SawnOffShotgun, "Sawed-Off Shotgun" },
            { WeaponHash.AssaultRifle, "Assault Rifle" },
            { WeaponHash.CarbineRifle, "Carbine Rifle" },
            { WeaponHash.SniperRifle, "Sniper Rifle" },
            { WeaponHash.Knife, "Chaqo (Knife)" },
            { WeaponHash.Bat, "Dar (Bat)" },
            { WeaponHash.Hammer, "Chakuji Asin" }
        };

        foreach (var kv in checkList)
        {
            if (target.Weapons.HasWeapon(kv.Key))
            {
                targetWeapons.Add(kv.Key);
                targetWeaponNames.Add(kv.Value);
            }
        }

        OpenMenu(ActiveMenu.RobberyPocket);
    }
    private void DoPutInVehicle(Ped player)
    {
        Ped target = GetClosestPed(player, 5.0f);
        if (target == null || !Function.Call<bool>(Hash.DECOR_GET_BOOL, target, "Malo_Cuff"))
        {
            GTA.UI.Notification.Show("~r~Sarata dabet kasik kalapcha bkayt!");
            return;
        }

        Vehicle veh = World.GetClosestVehicle(player.Position, 8.0f);
        if (veh == null || !veh.Exists())
        {
            GTA.UI.Notification.Show("~r~Hich sayarayak la nzikt niya!");
            return;
        }

        VehicleSeat[] seats = new VehicleSeat[] { VehicleSeat.RightRear, VehicleSeat.LeftRear, VehicleSeat.Passenger };
        foreach (VehicleSeat seat in seats)
        {
            if (veh.IsSeatFree(seat))
            {
                Function.Call(Hash.NETWORK_REQUEST_CONTROL_OF_ENTITY, target);
                target.SetIntoVehicle(veh, seat);
                GTA.UI.Notification.Show(target.IsPlayer ? "~g~Ferman nardra hawrekaw bcheta naw sayara!" : "~g~Kasaka xraya naw sayara!");
                return;
            }
        }
        GTA.UI.Notification.Show("~r~Kushni batal la sayarakada niya!");
    }

    private void DoTakeOutVehicle(Ped player)
    {
        Vehicle veh = World.GetClosestVehicle(player.Position, 8.0f);
        if (veh == null || !veh.Exists())
        {
            GTA.UI.Notification.Show("~r~Hich sayarayak la nzikt niya!");
            return;
        }

        foreach (Ped p in veh.Occupants)
        {
            if (p != player && Function.Call<bool>(Hash.DECOR_GET_BOOL, p, "Malo_Cuff"))
            {
                Function.Call(Hash.NETWORK_REQUEST_CONTROL_OF_ENTITY, p);
                p.Task.LeaveVehicle(veh, LeaveVehicleFlags.WarpOut);
                GTA.UI.Notification.Show(p.IsPlayer ? "~y~Ferman nardra hawrekaw la sayara darchet!" : "~y~Kasaka la sayara henraya darawa!");
                return;
            }
        }
        GTA.UI.Notification.Show("~r~Kasaka la naw sayarada niya!");
    }

    private void SpawnPoliceVehicle(Ped player, string modelName)
    {
        Model model = new Model(modelName);
        model.Request(3000);
        if (!model.IsInCdImage || !model.IsValid)
        {
            GTA.UI.Notification.Show("~r~Model load nabu!");
            return;
        }

        Vector3 spawnPos = player.Position + player.ForwardVector * 3.5f;
        Vehicle veh = World.CreateVehicle(model, spawnPos, player.Heading);
        if (veh != null && veh.Exists())
        {
            Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
            int netId = Function.Call<int>(Hash.VEH_TO_NET, veh);
            Function.Call(Hash.SET_NETWORK_ID_EXISTS_ON_ALL_MACHINES, netId, true);
            player.SetIntoVehicle(veh, VehicleSeat.Driver);
            GTA.UI.Notification.Show("~g~Sayaray Police bo Online amadaya!");
        }
        else
        {
            GTA.UI.Notification.Show("~r~Kisha haya la Spawn!");
        }
        model.MarkAsNoLongerNeeded();
    }

    private void DrawKurdMenu()
    {
        string title = "";
        string footer = "[Up/Down] Jula | [A / Sprint] Dagrtin | [X / Jump] Daxstn";

        if (currentMenu == ActiveMenu.RoleMain) { title = "KAM BASH HALDABZHERIT?"; footer = "[Up/Down] Jula | [A] Dagrtin | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.RolePolice) { title = "JLI POLICE HALBZHERA"; footer = "[Up/Down] Jula | [A] Dagrtin | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.RoleGang) { title = "JLI GANG HALBZHERA"; footer = "[Up/Down] Jula | [A] Dagrtin | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.PoliceAction) { title = "MENUY POLICE W DZIKRDN"; }
        else if (currentMenu == ActiveMenu.RobberyPocket) { title = "SHTAKANI NAW GIRFANI"; footer = "[Up/Down] Jula | [A] Brdn | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.Garage) { title = "GARAJI SAYARAY POLICE"; }

        List<string> items = GetMenuItems();
        float x = 0.50f;
        float y = 0.30f;
        float width = 0.34f;

        Function.Call(Hash.DRAW_RECT, x, y - 0.08f, width, 0.08f, 220, 20, 20, 215);
        Function.Call(Hash.DRAW_RECT, x, y, width, 0.08f, 250, 250, 250, 215);
        Function.Call(Hash.DRAW_RECT, x, y + 0.08f, width, 0.08f, 20, 150, 40, 215);
        Function.Call(Hash.DRAW_RECT, x, y, 0.035f, 0.055f, 255, 200, 0, 230);

        DrawText2D(title, x, y - 0.105f, 0.42f, Color.White, true);

        for (int i = 0; i < items.Count; i++)
        {
            float itemY = (y - 0.065f) + (i * 0.035f);
            bool isSel = (i == selectedIndex);
            string text = isSel ? "> " + items[i] + " <" : items[i];
            Color col = isSel ? Color.Red : Color.Black;
            DrawText2D(text, x, itemY, 0.36f, col, true);
        }

        DrawText2D(footer, x, y + 0.13f, 0.28f, Color.White, true);
    }

    private void DrawText2D(string text, float x, float y, float scale, Color color, bool center)
    {
        Function.Call(Hash.SET_TEXT_FONT, 4);
        Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
        Function.Call(Hash.SET_TEXT_COLOUR, color.R, color.G, color.B, color.A);
        Function.Call(Hash.SET_TEXT_CENTRE, center);
        Function.Call(Hash.SET_TEXT_OUTLINE);
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
    }
}

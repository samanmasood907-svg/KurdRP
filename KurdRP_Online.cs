using System;
using System.Collections.Generic;
using System.Drawing;
using GTA;
using GTA.Math;
using GTA.Native;

public class KurdRP_Online : Script
{
    private enum ActiveMenu { None, RoleMain, RolePolice, RoleGang, PoliceAction, RobberyPocket, Garage }
    private ActiveMenu currentMenu = ActiveMenu.None;
    private int selectedIndex = 0;
    private int tickCounter = 0;
    private bool initialMenuOpened = false;
    private bool wasInMultiplayer = false;

    private bool amICuffed = false;
    private Ped targetPed = null;
    private int targetCash = 0;
    private List<WeaponHash> targetWeapons = new List<WeaponHash>();
    private List<string> targetWeaponNames = new List<string>();
    private HashSet<int> robbedEntities = new HashSet<int>();

    private Vector3 garagePos = new Vector3(435.5f, -1017.5f, 27.7f);
    private bool inGarageZone = false;
    private int buttonCooldown = 0;

    public KurdRP_Online()
    {
        Tick += OnTick;
    }

    private void OnTick(object sender, EventArgs e)
    {
        Ped player = Game.Player.Character;
        if (player == null || !player.Exists()) return;

        // ١. پاککردنەوەی نەخشە
        CleanMapBlips();

        // ٢. کردنەوەی خۆکاری Role Selector لە سەرەتای یارییەکە و لە کاتی چوونە ناو ڕوومی ئۆنلاین
        tickCounter++;
        bool isNetworked = Function.Call<bool>(Hash.NETWORK_IS_SESSION_STARTED);

        if (!initialMenuOpened && tickCounter > 100 && !Function.Call<bool>(Hash.IS_SCREEN_FADED_OUT))
        {
            initialMenuOpened = true;
            OpenMenu(ActiveMenu.RoleMain);
        }

        if (isNetworked && !wasInMultiplayer)
        {
            wasInMultiplayer = true;
            OpenMenu(ActiveMenu.RoleMain);
        }
        else if (!isNetworked)
        {
            wasInMultiplayer = false;
        }

        // ٣. کردنەوەی مێنیوەکان بە دوگمەکانی سەر شاشەی ئایفۆن (بەبێ پێویستبوون بە کیبۆرد!)
        if (buttonCooldown > 0) buttonCooldown--;
        if (buttonCooldown == 0)
        {
            // Aim (25) + Cover / RB (44) = کردنەوەی مێنیوی پۆلیس و دزیکردن
            bool aimPressed = Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 25) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25);
            bool coverJustPressed = Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, 44) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 44);
            bool stealthJustPressed = Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, 36) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 36);

            if (aimPressed && coverJustPressed)
            {
                buttonCooldown = 15;
                if (currentMenu == ActiveMenu.PoliceAction || currentMenu == ActiveMenu.RobberyPocket)
                    currentMenu = ActiveMenu.None;
                else
                    OpenMenu(ActiveMenu.PoliceAction);
            }
            // Aim (25) + Stealth / L3 (36) = کردنەوەی مێنیوی Role Selector
            else if (aimPressed && stealthJustPressed)
            {
                buttonCooldown = 15;
                if (currentMenu == ActiveMenu.RoleMain || currentMenu == ActiveMenu.RolePolice || currentMenu == ActiveMenu.RoleGang)
                    currentMenu = ActiveMenu.None;
                else
                    OpenMenu(ActiveMenu.RoleMain);
            }
        }

        CheckCuffStatus(player);

        // ٤. بازنەی گەراجی پۆلیس لە Mission Row
        float distToGarage = player.Position.DistanceTo(garagePos);
        if (distToGarage < 45.0f)
        {
            Function.Call(Hash.DRAW_MARKER, 1, garagePos.X, garagePos.Y, garagePos.Z - 1.0f, 0f, 0f, 0f, 0f, 0f, 0f, 2.5f, 2.5f, 1.0f, 0, 110, 255, 160, false, true, 2, false, null, null, false);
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

        // ٥. کۆنتڕۆڵ و کێشانی مێنیوەکە
        if (currentMenu != ActiveMenu.None)
        {
            HandleMenuControls();
            DrawKurdMenu();
        }
    }
    private void CleanMapBlips()
    {
        int blip = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, 1);
        for (int i = 0; i < 600; i++)
        {
            if (i == 1 || i == 60 || i == 8) continue;
            int b = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, i);
            while (Function.Call<bool>(Hash.DOES_BLIP_EXIST, b))
            {
                Function.Call(Hash.SET_BLIP_ALPHA, b, 0);
                b = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, i);
            }
        }
    }

    private void OpenMenu(ActiveMenu menu)
    {
        currentMenu = menu;
        selectedIndex = 0;
        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
    }

    private void CheckCuffStatus(Ped player)
    {
        if (Function.Call<bool>(Hash.DECOR_EXIST_ON, player, "Malo_Cuff"))
        {
            bool cuffed = Function.Call<bool>(Hash.DECOR_GET_BOOL, player, "Malo_Cuff");
            if (cuffed && !amICuffed)
            {
                amICuffed = true;
                ShowNotif("~r~To kalapcha krayt la layan hawrekawa!");
            }
            else if (!cuffed && amICuffed)
            {
                amICuffed = false;
                player.Task.ClearAll();
                ShowNotif("~g~Kalapchakat krayawa!");
            }
        }

        if (amICuffed)
        {
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 25, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 37, true);
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 23, true);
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

        // ڕێگریکردن لە بازدان و ڕاکردن لە کاتی بەکارهێنانی مێنیو
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 21, true); // Sprint (A)
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 22, true); // Jump (X)
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 27, true); // Phone Up
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 173, true); // Phone Down

        // جوڵە بۆ سەرەوە (D-Pad Up = 172 یان 27)
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 172) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 27))
        {
            selectedIndex = (selectedIndex - 1 + itemCount) % itemCount;
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }
        // جوڵە بۆ خوارەوە (D-Pad Down = 173 یان 187)
        else if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 173) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 187))
        {
            selectedIndex = (selectedIndex + 1) % itemCount;
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }

        // هەڵبژاردن بە دوگمەی Sprint (A = 21) یان FrontendAccept (201)
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 21) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 201))
        {
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "SELECT", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
            ExecuteMenuAction();
        }

        // گەڕانەوە / داخستن بە دوگمەی Jump (X = 22) یان FrontendCancel (202)
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 22) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 202))
        {
            Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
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
                    ShowNotif("~r~Hich parayaki cashi pe niya!");
                else
                {
                    Game.Player.Money += targetCash;
                    ShowNotif("~g~$" + targetCash + " Cash zyad bu bo naw parakant!");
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
                        ShowNotif("~r~Am chakat peshtr peya, natwanit bibayt!");
                    }
                    else
                    {
                        player.Weapons.Give(wh, 120, true, true);
                        if (targetPed != null && targetPed.Exists()) targetPed.Weapons.Remove(wh);
                        ShowNotif("~g~Chak u (120) fishak zyad bun bo naw ashyakant!");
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
        int hash = Function.Call<int>(Hash.GET_HASH_KEY, modelName);
        Function.Call(Hash.REQUEST_MODEL, hash);
        for (int i = 0; i < 50 && !Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash); i++)
        {
            Script.Wait(10);
        }
        if (Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash))
        {
            Function.Call(Hash.SET_PLAYER_MODEL, Game.Player.Handle, hash);
            Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, hash);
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
            ShowNotif("~r~Hich kasik la nzikt niya!");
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
            ShowNotif(target.IsPlayer ? "~b~Hawrekaw dastgir kra! (Online Sync)" : "~b~Kasaka kalapcha kra!");
        }
        else
        {
            Function.Call(Hash.DECOR_SET_BOOL, target, "Malo_Cuff", false);
            target.Task.ClearAll();
            target.BlockPermanentEvents = false;
            ShowNotif("~g~Kalapchaka krayawa!");
        }
    }

    private void DoOpenRobbery(Ped player)
    {
        Ped target = GetClosestPed(player, 3.5f);
        if (target == null)
        {
            ShowNotif("~r~Zor la kasaka durit, nzik bba bo pshknin!");
            return;
        }

        bool isTargetCuffed = Function.Call<bool>(Hash.DECOR_GET_BOOL, target, "Malo_Cuff");
        if (!isTargetCuffed && !target.IsDead)
        {
            ShowNotif("~r~Sarata dabet kasaka kalapcha bkayt inja dzi le bkayt!");
            return;
        }

        targetPed = target;
        targetWeapons.Clear();
        targetWeaponNames.Clear();

        if (robbedEntities.Contains(target.Handle))
        {
            ShowNotif("~y~Am shtat peshtr brduwa!");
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
            ShowNotif("~r~Sarata dabet kasik kalapcha bkayt!");
            return;
        }

        Vehicle veh = World.GetClosestVehicle(player.Position, 8.0f);
        if (veh == null || !veh.Exists())
        {
            ShowNotif("~r~Hich sayarayak la nzikt niya!");
            return;
        }

        VehicleSeat[] seats = new VehicleSeat[] { VehicleSeat.RightRear, VehicleSeat.LeftRear, VehicleSeat.Passenger };
        foreach (VehicleSeat seat in seats)
        {
            if (veh.IsSeatFree(seat))
            {
                Function.Call(Hash.NETWORK_REQUEST_CONTROL_OF_ENTITY, target);
                target.SetIntoVehicle(veh, seat);
                ShowNotif(target.IsPlayer ? "~g~Ferman nardra hawrekaw bcheta naw sayara!" : "~g~Kasaka xraya naw sayara!");
                return;
            }
        }
        ShowNotif("~r~Kushni batal la sayarakada niya!");
    }

    private void DoTakeOutVehicle(Ped player)
    {
        Vehicle veh = World.GetClosestVehicle(player.Position, 8.0f);
        if (veh == null || !veh.Exists())
        {
            ShowNotif("~r~Hich sayarayak la nzikt niya!");
            return;
        }

        foreach (Ped p in veh.Occupants)
        {
            if (p != player && Function.Call<bool>(Hash.DECOR_GET_BOOL, p, "Malo_Cuff"))
            {
                Function.Call(Hash.NETWORK_REQUEST_CONTROL_OF_ENTITY, p);
                p.Task.LeaveVehicle(veh, LeaveVehicleFlags.WarpOut);
                ShowNotif(p.IsPlayer ? "~y~Ferman nardra hawrekaw la sayara darchet!" : "~y~Kasaka la sayara henraya darawa!");
                return;
            }
        }
        ShowNotif("~r~Kasaka la naw sayarada niya!");
    }

    private void SpawnPoliceVehicle(Ped player, string modelName)
    {
        int hash = Function.Call<int>(Hash.GET_HASH_KEY, modelName);
        Function.Call(Hash.REQUEST_MODEL, hash);
        for (int i = 0; i < 50 && !Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash); i++)
        {
            Script.Wait(10);
        }

        if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash))
        {
            ShowNotif("~r~Model load nabu!");
            return;
        }

        Vector3 spawnPos = player.Position + player.ForwardVector * 3.5f;
        int vehHandle = Function.Call<int>(Hash.CREATE_VEHICLE, hash, spawnPos.X, spawnPos.Y, spawnPos.Z, player.Heading, true, true, false);
        if (vehHandle != 0)
        {
            Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, vehHandle, true, true);
            int netId = Function.Call<int>(Hash.VEH_TO_NET, vehHandle);
            Function.Call(Hash.SET_NETWORK_ID_EXISTS_ON_ALL_MACHINES, netId, true);
            Function.Call(Hash.SET_PED_INTO_VEHICLE, player.Handle, vehHandle, -1);
            ShowNotif("~g~Sayaray Police bo Online amadaya!");
        }
        Function.Call(Hash.SET_MODEL_AS_NO_LONGER_NEEDED, hash);
    }

    private void ShowNotif(string msg)
    {
        Function.Call(Hash.BEGIN_TEXT_COMMAND_THEFEED_POST, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, msg);
        Function.Call(Hash.END_TEXT_COMMAND_THEFEED_POST_TICKER, false, true);
    }

    private void DrawKurdMenu()
    {
        string title = "";
        string footer = "[D-Pad] Jula | [Sprint/A] Dagrtin | [Jump/X] Daxstn";

        if (currentMenu == ActiveMenu.RoleMain) { title = "KAM BASH HALDABZHERIT?"; footer = "[D-Pad] Jula | [A] Dagrtin | [X] Daxstn"; }
        else if (currentMenu == ActiveMenu.RolePolice) { title = "JLI POLICE HALBZHERA"; footer = "[D-Pad] Jula | [A] Dagrtin | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.RoleGang) { title = "JLI GANG HALBZHERA"; footer = "[D-Pad] Jula | [A] Dagrtin | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.PoliceAction) { title = "MENUY POLICE W DZIKRDN"; }
        else if (currentMenu == ActiveMenu.RobberyPocket) { title = "SHTAKANI NAW GIRFANI"; footer = "[D-Pad] Jula | [A] Brdn | [X] Garanawa"; }
        else if (currentMenu == ActiveMenu.Garage) { title = "GARAJI SAYARAY POLICE"; }

        List<string> items = GetMenuItems();
        float x = 0.50f;
        float y = 0.24f;
        float width = 0.34f;

        // کێشانی ئاڵای کوردستان (کەمێک لە سەرەوەتر تا نەکەوێتە سەر دوگمەکان)
        Function.Call(Hash.DRAW_RECT, x, y - 0.08f, width, 0.08f, 220, 20, 20, 220);
        Function.Call(Hash.DRAW_RECT, x, y, width, 0.08f, 250, 250, 250, 220);
        Function.Call(Hash.DRAW_RECT, x, y + 0.08f, width, 0.08f, 20, 150, 40, 220);
        Function.Call(Hash.DRAW_RECT, x, y, 0.035f, 0.055f, 255, 200, 0, 240);

        DrawText2D(title, x, y - 0.105f, 0.42f, Color.White, true);

        for (int i = 0; i < items.Count; i++)
        {
            float itemY = (y - 0.065f) + (i * 0.035f);
            bool isSel = (i == selectedIndex);
            string text = isSel ? "> " + items[i] + " <" : items[i];
            Color col = isSel ? Color.Red : Color.Black;
            DrawText2D(text, x, itemY, 0.36f, col, true);
        }

        DrawText2D(footer, x, y + 0.125f, 0.28f, Color.White, true);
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

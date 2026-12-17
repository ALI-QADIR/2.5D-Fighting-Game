// [CHECK] unplug_replug: removing VPad1 removes P1's pawn and camera rig; re-adding it respawns P1 at the same point.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

var steps = new List<(float at, Action act)>();
float t0 = Time.time;
Action tick = null;
tick = () => { float t = Time.time - t0; while (steps.Count > 0 && steps[0].at <= t) { var s = steps[0]; steps.RemoveAt(0); try { s.act(); } catch (Exception e) { Debug.Log("[CHECK] script-error FAIL " + e.Message); } } if (steps.Count == 0) InputSystem.onBeforeUpdate -= tick; };
void At(float time, Action a) { steps.Add((time, a)); steps.Sort((x, y) => x.at.CompareTo(y.at)); }
void Check(string name, bool pass, string detail) => Debug.Log($"[CHECK] {name} {(pass ? "PASS" : "FAIL")} {detail}");
Smash.Player.CharacterPawn P1() => Object.FindObjectsByType<Smash.Player.CharacterPawn>(FindObjectsSortMode.None).FirstOrDefault(p => p.PlayerIndex == 1);
bool Rig1() => Object.FindObjectsByType<Smash.World.KOTH.PlayerCameraRig>(FindObjectsSortMode.None).Any(r => r.PlayerIndex == 1);

var spawn1 = Object.FindObjectsByType<Smash.World.KOTH.SpawnPoint>(FindObjectsSortMode.None).OrderBy(s => s.name).ElementAt(1).transform.position;
InputDevice pad = Gamepad.all.First(g => g.name == "VPad1");
At(0f, () => InputSystem.RemoveDevice(pad));
At(1f, () => Check("unplug.pawn-and-rig-removed", P1() == null && !Rig1(), $"pawnP1={(P1() != null)} rigP1={Rig1()}"));
At(1.2f, () => InputSystem.AddDevice(pad));
At(2.4f, () =>
{
    var p = P1();
    bool ok = p != null && Rig1() && Vector3.Distance(new Vector3(p.transform.position.x, 0, p.transform.position.z), new Vector3(spawn1.x, 0, spawn1.z)) < 0.5f;
    Check("replug.respawn-same-point", ok, p == null ? "no P1 pawn" : $"P1@{p.transform.position:F1} spawn={spawn1:F1} rig={Rig1()}");
});
InputSystem.onBeforeUpdate += tick;
return "unplug/replug check scheduled (~2.5 s)";

// [CHECK] join: 4 virtual pads join as P0..P3 at distinct spawn points; a 5th pad is ignored.
// Run in Play Mode in KOTH_Prototype.unity (see README.md). Logs "[CHECK] <name> PASS|FAIL <details>".
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

void Press(Gamepad p, bool down) { using (StateEvent.From(p, out var ev)) { p.buttonEast.WriteValueIntoEvent(down ? 1f : 0f, ev); InputSystem.QueueEvent(ev); } } // buttons are bitfields: no delta events
var steps = new List<(float at, Action act)>();
float t0 = Time.time;
Action tick = null;
tick = () => { float t = Time.time - t0; while (steps.Count > 0 && steps[0].at <= t) { var s = steps[0]; steps.RemoveAt(0); try { s.act(); } catch (Exception e) { Debug.Log("[CHECK] script-error FAIL " + e.Message); } } if (steps.Count == 0) InputSystem.onBeforeUpdate -= tick; };
void At(float time, Action a) { steps.Add((time, a)); steps.Sort((x, y) => x.at.CompareTo(y.at)); }
void Check(string name, bool pass, string detail) => Debug.Log($"[CHECK] {name} {(pass ? "PASS" : "FAIL")} {detail}");

int existing = Gamepad.all.Count(g => g.name.StartsWith("VPad"));
for (int i = 0; i < 5; i++)
{
    int n = i;
    At(0.4f * n, () => { var pad = InputSystem.AddDevice<Gamepad>("VPad" + (existing + n)); Press(pad, true); });
    At(0.4f * n + 0.15f, () => { var pad = Gamepad.all.First(g => g.name == "VPad" + (existing + n)); Press(pad, false); });
}
At(3f, () =>
{
    var pawns = Object.FindObjectsByType<Smash.Player.CharacterPawn>(FindObjectsSortMode.None).OrderBy(p => p.PlayerIndex).ToList();
    var spawns = Object.FindObjectsByType<Smash.World.KOTH.SpawnPoint>(FindObjectsSortMode.None).OrderBy(s => s.name).ToList();
    bool fourPawns = pawns.Count == 4 && pawns.Select(p => p.PlayerIndex).SequenceEqual(new[] { 0, 1, 2, 3 });
    Check("join.four-pawns", fourPawns, $"pawns=[{string.Join(",", pawns.Select(p => p.PlayerIndex))}] playerInputs={PlayerInput.all.Count}");
    bool atSpawns = fourPawns && spawns.Count >= 4 && pawns.All(p => Vector3.Distance(Flat(p.transform.position), Flat(spawns[p.PlayerIndex].transform.position)) < 0.5f);
    Check("join.distinct-spawns", atSpawns, string.Join(" ", pawns.Select(p => $"P{p.PlayerIndex}@{p.transform.position:F1}")));
    Check("join.fifth-ignored", PlayerInput.all.Count == 4, $"playerInputs={PlayerInput.all.Count}");
    Check("join.idle-grounded", pawns.All(p => p.IsGrounded()), string.Join(" ", pawns.Select(p => $"P{p.PlayerIndex}:{p.CurrentState?.GetType().Name}")));
    var rigs = Object.FindObjectsByType<Smash.World.KOTH.PlayerCameraRig>(FindObjectsSortMode.None);
    int listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(a => a.isActiveAndEnabled);
    Check("join.camera-rigs", rigs.Length == 4 && listeners == 1, $"rigs={rigs.Length} activeListeners={listeners}");
});
static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
InputSystem.onBeforeUpdate += tick;
return "join check scheduled (~3 s)";

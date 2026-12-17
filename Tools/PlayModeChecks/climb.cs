// [CHECK] climb: P0 walks from the bottom of the front ground ramp to the summit centre via waypoints, steered every
// frame inside Unity. Must stay grounded on every waypoint and finish at y ~10.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

var pawn = Object.FindObjectsByType<Smash.Player.CharacterPawn>(FindObjectsSortMode.None).First(p => p.PlayerIndex == 0);
var pad = Gamepad.all.First(g => g.name == "VPad0");
var rig = Object.FindObjectsByType<Smash.World.KOTH.PlayerCameraRig>(FindObjectsSortMode.None).First(r => r.PlayerIndex == 0);
var wps = new[] { new Vector3(-9f, 0, 13.5f), new Vector3(-9f, 0, 11f), new Vector3(8.5f, 0, 11f), new Vector3(8.5f, 0, 8.5f), new Vector3(-6.5f, 0, 8.5f), new Vector3(-6.5f, 0, 6f), new Vector3(0f, 0, 0f) };
var expectY = new[] { 5f, 5f, 5f, 5f, 10f, 10f, 10f };
InputSystem.QueueDeltaStateEvent(pad.leftStick, Vector2.zero);
pawn.SetCameraRelativeTo(null);
var rb = pawn.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; rb.position = new Vector3(11.5f, 0.2f, 13.5f); pawn.transform.position = rb.position;
int i = 0; float start = Time.time; Vector2 last = new Vector2(9, 9); bool allGrounded = true; string trace = "";
Action tick = null;
void Finish(bool ok, string why)
{
    InputSystem.QueueDeltaStateEvent(pad.leftStick, Vector2.zero); InputSystem.onBeforeUpdate -= tick;
    pawn.SetCameraRelativeTo(rig.OutputCamera.transform);
    Debug.Log($"[CHECK] climb.ground-to-summit {(ok ? "PASS" : "FAIL")} {why} t={Time.time - start:F1}s {trace}");
}
tick = () =>
{
    if (Time.time - start < 0.4f) return; // settle after teleport
    var p = pawn.transform.position; var d = wps[i] - p; d.y = 0;
    if (p.y < -2f) { Finish(false, $"fell off at {p:F1} heading to wp{i}"); return; }
    if (d.magnitude < 0.5f)
    {
        bool g = pawn.IsGrounded() && Mathf.Abs(p.y - expectY[i]) < 0.3f; allGrounded &= g;
        trace += $"wp{i}:y={p.y:F1}{(g ? "" : "!")} ";
        if (++i >= wps.Length) { Finish(allGrounded, allGrounded ? "all waypoints grounded at expected height" : "a waypoint was off-height/airborne"); return; }
        d = wps[i] - p; d.y = 0;
    }
    if (Time.time - start > 40f) { Finish(false, $"timeout at wp{i} pos={p:F1}"); return; }
    var s = new Vector2(d.x, d.z).normalized;
    if ((s - last).sqrMagnitude > 0.0004f) { InputSystem.QueueDeltaStateEvent(pad.leftStick, s); last = s; }
};
InputSystem.onBeforeUpdate += tick;
return "climb check running (~20 s, 40 s timeout)";

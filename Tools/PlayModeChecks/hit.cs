// [CHECK] hit: P0's main attack (East tap: damage + knockback 20) pushes P1 along the attacker->target vector,
// on X and on Z; a runtime BreakableProp cube reacts to the same attack. Uses public API and position deltas only.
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

var pawns = Object.FindObjectsByType<Smash.Player.CharacterPawn>(FindObjectsSortMode.None);
var p0 = pawns.First(p => p.PlayerIndex == 0); var p1 = pawns.First(p => p.PlayerIndex == 1);
var pad0 = Gamepad.all.First(g => g.name == "VPad0");
var rig0 = Object.FindObjectsByType<Smash.World.KOTH.PlayerCameraRig>(FindObjectsSortMode.None).First(r => r.PlayerIndex == 0);
void Teleport(Smash.Player.CharacterPawn pw, Vector3 p) { var rb = pw.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; rb.position = p; pw.transform.position = p; }
void Stick(float x, float y) => InputSystem.QueueDeltaStateEvent(pad0.leftStick, new Vector2(x, y));
void Attack(float at) { At(at, () => Press(pad0, true)); At(at + 0.08f, () => Press(pad0, false)); }
Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
Vector3 before = default, expected = default; GameObject prop = null;

void HitCase(string name, float at, Vector2 faceStick)
{
    At(at, () => { p0.SetCameraRelativeTo(null); Teleport(p0, new Vector3(-2f, 10.2f, 2f)); Stick(faceStick.x, faceStick.y); });
    At(at + 0.25f, () => Stick(0, 0));
    At(at + 0.9f, () => { var f = Flat(p0.transform.right).normalized; Teleport(p1, p0.transform.position + f * 1.0f); expected = f; });
    At(at + 1.4f, () => before = p1.transform.position);
    Attack(at + 1.45f);
    At(at + 2.4f, () =>
    {
        var d = Flat(p1.transform.position - before);
        float ang = d.sqrMagnitude > 1e-4f ? Vector3.Angle(d, expected) : 180f;
        // Baseline (M4, tap): ~0.17 m. Grounded knockback is mostly cancelled by ground deceleration; later passes must match it.
        Check(name, d.magnitude > 0.1f && d.magnitude < 0.3f && ang < 20f, $"push={d:F2} expected={expected:F2} angle={ang:F1}deg p1State={p1.CurrentState?.GetType().Name}");
    });
}
// x-axis: P0 faces +X (stick right). z-axis: P0 faces -Z (stick down; stick up would jump).
HitCase("hit.knockback-x-axis", 0f, new Vector2(1f, 0f));
HitCase("hit.knockback-z-axis", 3f, new Vector2(0f, -1f));
// BreakableProp created at runtime in front of P0.
At(6f, () =>
{
    Teleport(p1, new Vector3(5f, 10.2f, -5f)); Teleport(p0, new Vector3(-2f, 10.2f, 2f));
    var f = Flat(p0.transform.right).normalized; expected = f;
    prop = GameObject.CreatePrimitive(PrimitiveType.Cube); prop.name = "CheckProp"; prop.transform.localScale = Vector3.one * 0.8f;
    prop.transform.position = p0.transform.position + f * 1.0f + Vector3.up * 0.9f;
    prop.AddComponent<Rigidbody>(); prop.AddComponent<Smash.World.KOTH.BreakableProp>();
});
At(6.6f, () => before = prop.transform.position);
Attack(6.65f);
At(7.6f, () =>
{
    var bp = prop.GetComponent<Smash.World.KOTH.BreakableProp>();
    var d = Flat(prop.transform.position - before);
    float ang = d.sqrMagnitude > 1e-4f ? Vector3.Angle(d, expected) : 180f;
    Check("hit.breakable-prop", bp.Health < 30f && d.magnitude > 0.2f && ang < 30f, $"health={bp.Health:F1} push={d:F2} angle={ang:F1}deg");
    Object.Destroy(prop);
    p0.SetCameraRelativeTo(rig0.OutputCamera.transform);
});
InputSystem.onBeforeUpdate += tick;
return "hit check scheduled (~8 s)";

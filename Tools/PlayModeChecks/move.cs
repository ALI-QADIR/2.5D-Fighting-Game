// [CHECK] move: P0 on the summit, world-relative steering. Full tilt speed, 30% tilt speed, facing vs movement,
// facing kept on release. Measured from position deltas (no private fields), so it survives the M5 refactor.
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

var pawn = Object.FindObjectsByType<Smash.Player.CharacterPawn>(FindObjectsSortMode.None).First(p => p.PlayerIndex == 0);
var pad = Gamepad.all.First(g => g.name == "VPad0");
var rig = Object.FindObjectsByType<Smash.World.KOTH.PlayerCameraRig>(FindObjectsSortMode.None).First(r => r.PlayerIndex == 0);
void Stick(float x, float y) => InputSystem.QueueDeltaStateEvent(pad.leftStick, new Vector2(x, y));
void Teleport(Vector3 p) { var rb = pawn.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; rb.position = p; pawn.transform.position = p; }
Vector3 a = default; float yawAtRelease = 0;
Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

At(0f, () => { Stick(0, 0); pawn.SetCameraRelativeTo(null); Teleport(new Vector3(-4f, 10.2f, 0f)); });
At(0.6f, () => Stick(1f, 0f));                   // full right = world +X
At(1.1f, () => a = pawn.transform.position);
At(1.6f, () =>
{
    var d = Flat(pawn.transform.position - a); float speed = d.magnitude / 0.5f;
    Check("move.full-tilt-speed", Mathf.Abs(speed - 5f) < 0.5f, $"speed={speed:F2} (expect ~5)");
    float ang = Vector3.Angle(d, Flat(pawn.transform.right));
    Check("move.facing-follows-movement", ang < 5f, $"angle={ang:F1}deg dir={d.normalized:F2}");
    Check("move.state-moving", pawn.CurrentState?.GetType().Name == "Moving", $"state={pawn.CurrentState?.GetType().Name}");
    Stick(-0.3f, 0f);                                // 30% left: turns around, slow walk
});
At(2.6f, () => a = pawn.transform.position);
At(3.1f, () =>
{
    var d = Flat(pawn.transform.position - a); float speed = d.magnitude / 0.5f;
    Check("move.partial-tilt-speed", speed > 0.6f && speed < 1.6f, $"speed={speed:F2} (expect ~1.1 after deadzone)");
    float ang = Vector3.Angle(d, Flat(pawn.transform.right));
    Check("move.turnaround-facing", ang < 5f, $"angle={ang:F1}deg");
    yawAtRelease = pawn.transform.eulerAngles.y;
    Stick(0, 0);
});
At(3.4f, () => a = pawn.transform.position);
At(3.9f, () =>
{
    float drift = Flat(pawn.transform.position - a).magnitude;
    Check("move.stops-on-release", drift < 0.05f, $"drift={drift:F3}");
    Check("move.keeps-facing", Mathf.Abs(Mathf.DeltaAngle(yawAtRelease, pawn.transform.eulerAngles.y)) < 1f, $"yaw {yawAtRelease:F1}->{pawn.transform.eulerAngles.y:F1}");
    Check("move.idle-grounded", pawn.IsGrounded() && pawn.CurrentState?.GetType().Name == "Idle", $"state={pawn.CurrentState?.GetType().Name}");
    pawn.SetCameraRelativeTo(rig.OutputCamera.transform);
});
InputSystem.onBeforeUpdate += tick;
return "move check scheduled (~4 s)";

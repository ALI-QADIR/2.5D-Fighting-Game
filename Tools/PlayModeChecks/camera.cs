// [CHECK] camera: P0's climb orbit (yaw wraps, pitch clamps -10/60), deoccluder keeps the camera out of the hill,
// SwitchToSummit/SwitchToClimb blend (~1.2 s, eased), right stick ignored on the summit, steering follows the summit cam.
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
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
var director = Object.FindFirstObjectByType<Smash.World.KOTH.CameraDirector>();
var brain = rig.GetComponent<CinemachineBrain>();
var orbit = GameObject.Find("ClimbCamera (P0)").GetComponent<CinemachineOrbitalFollow>();
var cam = rig.OutputCamera.transform;
void RStick(float x, float y) => InputSystem.QueueDeltaStateEvent(pad.rightStick, new Vector2(x, y));
void LStick(float x, float y) => InputSystem.QueueDeltaStateEvent(pad.leftStick, new Vector2(x, y));
void Teleport(Vector3 p) { var rb = pawn.GetComponent<Rigidbody>(); rb.linearVelocity = Vector3.zero; rb.position = p; pawn.transform.position = p; }
Vector3 Head() => pawn.transform.position + Vector3.up * 1.5f;
float yaw0 = 0; bool sawBlend = false; float blendEnd = -1; Vector3 p0 = default;

At(0f, () => { director.SwitchToClimb(0); LStick(0, 0); Teleport(new Vector3(0f, 10.2f, 0f)); pawn.SetCameraRelativeTo(cam); });
At(1.5f, () => { orbit.HorizontalAxis.Value = 90f; orbit.VerticalAxis.Value = 18f; yaw0 = orbit.HorizontalAxis.Value; RStick(1f, 0f); });
At(2.7f, () => { RStick(0, 0); float d = Mathf.Abs(Mathf.DeltaAngle(yaw0, orbit.HorizontalAxis.Value)); Check("camera.orbit-yaw", d > 90f, $"yaw {yaw0:F0}->{orbit.HorizontalAxis.Value:F0} (moved {d:F0}deg)"); RStick(0f, 1f); });
At(5.2f, () => { RStick(0, 0); Check("camera.pitch-min-clamp", Mathf.Approximately(orbit.VerticalAxis.Value, -10f), $"pitch={orbit.VerticalAxis.Value:F1}"); RStick(0f, -1f); });
At(8.2f, () => { RStick(0, 0); Check("camera.pitch-max-clamp", Mathf.Approximately(orbit.VerticalAxis.Value, 60f), $"pitch={orbit.VerticalAxis.Value:F1}"); });
// Deoccluder: pawn in front of the hill, camera orbited to the hill side.
At(8.4f, () => { Teleport(new Vector3(0f, 0.2f, 17f)); orbit.HorizontalAxis.Value = 0f; orbit.VerticalAxis.Value = 18f; });
At(10.4f, () =>
{
    bool inside = Physics.CheckSphere(cam.position, 0.2f, ~0, QueryTriggerInteraction.Ignore);
    bool los = !Physics.Linecast(cam.position, Head(), out var hit, 1, QueryTriggerInteraction.Ignore);
    float dist = Vector3.Distance(cam.position, Head());
    Check("camera.deoccluder", !inside && los && dist < 6.5f, $"camPos={cam.position:F1} dist={dist:F2} inside={inside} los={los}{(los ? "" : " blockedBy=" + hit.collider.name)}");
    Teleport(new Vector3(0f, 10.2f, 0f)); orbit.VerticalAxis.Value = 18f;
});
// Blend to summit.
At(11.5f, () => { director.SwitchToSummit(0); blendEnd = -1; });
for (int k = 1; k <= 20; k++) { float tt = 11.5f + k * 0.1f; At(tt, () => { if (brain.IsBlending) sawBlend = true; else if (sawBlend && blendEnd < 0) blendEnd = Time.time; }); }
At(13.8f, () =>
{
    Check("camera.summit-blend", sawBlend && director.IsOnSummit(0) && !(brain.ActiveVirtualCamera?.Name?.StartsWith("ClimbCamera") ?? true), $"blended={sawBlend} active={brain.ActiveVirtualCamera?.Name} onSummit={director.IsOnSummit(0)}");
    yaw0 = cam.eulerAngles.y; RStick(1f, 0f);
});
At(14.8f, () => { RStick(0, 0); Check("camera.rstick-ignored-on-summit", Mathf.Abs(Mathf.DeltaAngle(yaw0, cam.eulerAngles.y)) < 2f, $"camYaw {yaw0:F1}->{cam.eulerAngles.y:F1}"); p0 = pawn.transform.position; LStick(1f, 0f); });
At(15.4f, () =>
{
    LStick(0, 0);
    var d = pawn.transform.position - p0; d.y = 0;
    var camRight = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
    Check("camera.summit-relative-steering", Vector3.Angle(d, camRight) < 15f, $"moved={d:F2} camRight={camRight:F2}");
});
At(15.6f, () => { director.SwitchToClimb(0); sawBlend = false; });
for (int k = 1; k <= 16; k++) At(15.6f + k * 0.1f, () => { if (brain.IsBlending) sawBlend = true; });
At(17.6f, () => Check("camera.climb-blend-back", sawBlend && brain.ActiveVirtualCamera?.Name == "ClimbCamera (P0)", $"blended={sawBlend} active={brain.ActiveVirtualCamera?.Name}"));
InputSystem.onBeforeUpdate += tick;
return "camera check scheduled (~18 s)";

// Removes the virtual pads the checks added (run before leaving Play Mode).
using System.Linq;
using UnityEngine.InputSystem;
var v = InputSystem.devices.Where(d => d.name.StartsWith("VPad")).ToList();
foreach (var d in v) InputSystem.RemoveDevice(d);
return "removed " + v.Count + " virtual pads";

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PhilsObservatory
{
    /// <summary>
    /// Keeps clicks on this mod's windows from reaching what's behind them. The windows are drawn with IMGUI, which
    /// KSP's own "is the mouse over a window?" check can't see, and an input lock alone isn't enough: the editor's Move,
    /// Rotate and Root tools ignore it. So this answers that check for the windows' areas, and holds their locks. A
    /// click that starts on a window stays the window's until the button is up, even if it closes the window.
    /// </summary>
    public class ClickShield : BaseRaycaster
    {
        class Area { public Rect Rect; public ControlTypes Over, Off; public int Frame; public bool Grabbed; public float Left; }

        // How long a closed window's area still stops clicks: the second half of a double click, or a click made while
        // KSP was busy, would otherwise land on the ship. Its lock goes at once.
        const float Linger = 0.35f;

        static ClickShield instance;
        readonly Dictionary<string, Area> areas = new Dictionary<string, Area>();

        /// <summary>Call from OnGUI in every frame the window is up. `rect` is in screen pixels, y down. `over` is locked
        /// while the mouse is on the window, `off` while it's elsewhere.</summary>
        public static void Cover(string id, Rect rect, ControlTypes over, ControlTypes off = ControlTypes.None)
        {
            if (instance == null) instance = new GameObject("PhilsObservatory ClickShield").AddComponent<ClickShield>();
            if (!instance.areas.TryGetValue(id, out Area a)) instance.areas[id] = a = new Area();
            a.Rect = rect;
            a.Over = over;
            a.Off = off;
            a.Frame = Time.frameCount;
            a.Left = Linger;
        }

        // IMGUI handles a click before anything's Update, so a window the click closed counts for a moment longer.
        static bool Fresh(Area a) => Time.frameCount - a.Frame <= 2;

        static bool Holds(Area a, Vector2 mouse) => a.Grabbed || Fresh(a) && a.Rect.Contains(new Vector2(mouse.x, Screen.height - mouse.y));

        public override Camera eventCamera => null;
        public override int sortOrderPriority => int.MaxValue;    // IMGUI is drawn over all other UI

        public override void Raycast(PointerEventData e, List<RaycastResult> results)
        {
            var mouse = new Vector2(e.position.x, Screen.height - e.position.y);
            if (!areas.Values.Any(a => Holds(a, e.position) || a.Rect.Contains(mouse))) return;
            results.Add(new RaycastResult { gameObject = gameObject, module = this, screenPosition = e.position, index = results.Count });
        }

        void Update()
        {
            if (!AnyButton(Input.GetMouseButtonDown)) return;
            foreach (Area a in areas.Values) if (Holds(a, Input.mousePosition)) a.Grabbed = true;
        }

        void LateUpdate()
        {
            bool pressed = AnyButton(Input.GetMouseButton) || AnyButton(Input.GetMouseButtonUp);
            foreach (string id in areas.Keys.ToList())
            {
                Area a = areas[id];
                if (!pressed) a.Grabbed = false;
                if (!a.Grabbed && !Fresh(a))
                {
                    InputLockManager.RemoveControlLock(id);
                    // A long frame counts as a short one, since the clicks made during it all arrive after it.
                    a.Left -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    if (a.Left <= 0) areas.Remove(id);
                    continue;
                }
                // Compared with KSP's own record, so a lock another mod cleared is put back.
                ControlTypes want = Holds(a, Input.mousePosition) ? a.Over : a.Off;
                if (InputLockManager.GetControlLock(id) == want) continue;
                if (want == ControlTypes.None) InputLockManager.RemoveControlLock(id);
                else InputLockManager.SetControlLock(want, id);
            }
        }

        static bool AnyButton(System.Func<int, bool> state) => state(0) || state(1) || state(2);

        protected override void OnDestroy()
        {
            foreach (string id in areas.Keys) InputLockManager.RemoveControlLock(id);
            if (instance == this) instance = null;
            base.OnDestroy();
        }
    }
}

// Whether the player is typing, so our keys must not react. KSP has no answer to that, only a list of locks by name. Its mask
// KEYBOARDINPUT is no answer either: it covers about 40 controls and any lock on one of them matches it, like the stage lock
// (Alt+L), a probe without control or a mod that locks the camera.
using System.Collections.Generic;

namespace Lonapse
{
    public static class InputLocks
    {
        // The bits of ControlTypes PAUSE, STAGING and THROTTLE. A text field locks all three, because no letter may do anything
        // there. Locks for a lost connection, the map or the stages leave at least one of them free.
        const ulong Typing = 0x40 | 0x80 | 0x10;

        /// <summary>The name of a lock that means somebody types, null for none. One lock has to cover it all alone.</summary>
        public static string TypingLock(IEnumerable<KeyValuePair<string, ulong>> locks)
        {
            foreach (KeyValuePair<string, ulong> l in locks)
                if ((l.Value & Typing) == Typing) return l.Key ?? "";
            return null;
        }

#if !DC_OFFLINE_TEST
        /// <summary>A key of ours was pressed: true when it has to be ignored. The log says which lock did that.</summary>
        public static bool Block(string key)
        {
            try
            {
                string by = TypingLock(InputLockManager.lockStack);
                if (by == null) return false;
                Log.Info("The " + key + " key was ignored, the keyboard is locked by \"" + by + "\"");
                return true;
            }
            catch (System.Exception e) { Log.WarnOnce("inputlocks", "The input locks could not be read: " + e.Message); return false; }
        }
#endif
    }
}

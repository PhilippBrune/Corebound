using System;
using UnityEngine;

namespace Heartforge.SaveSystem
{
    // Where the saves live: the platform's folder - or, for testing two online clients on one PC
    // (COOP_ONLINE step 8), the folder after -saveroot, so their profiles and run saves stay apart and
    // never touch the owner's.
    public static class SaveRoot
    {
        private static string s_path;

        public static string Path => s_path ??= Resolve();

        private static string Resolve()
        {
            var args = Environment.GetCommandLineArgs();

            for (var index = 0; index + 1 < args.Length; index++)
            {
                if (args[index] == "-saveroot" && !string.IsNullOrWhiteSpace(args[index + 1]))
                {
                    return args[index + 1];
                }
            }

            return Application.persistentDataPath;
        }
    }
}

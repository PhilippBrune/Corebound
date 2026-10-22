using Corebound.MetaProgression;
using UnityEngine;

namespace Corebound.Editor.Tests
{
    // A throwaway container so HudAndProgressionTests can write SkillEffectData's private fields
    // through SerializedObject. Its own file: Unity creates a ScriptableObject only from a script
    // whose file has the class's name.
    public sealed class SkillEffectTestHolder : ScriptableObject
    {
        public SkillEffectData Effect = new SkillEffectData();
    }
}

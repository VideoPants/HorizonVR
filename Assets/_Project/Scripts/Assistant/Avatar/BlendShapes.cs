using UnityEngine;

namespace HorizonVR
{
    /// <summary>Finds a blendshape by name, ignoring the FBX prefix ("blendShape1.AA_VI_10_aa").</summary>
    public static class BlendShapes
    {
        public static int Find(Mesh mesh, string name)
        {
            if (mesh == null || string.IsNullOrEmpty(name)) return -1;
            var i = mesh.GetBlendShapeIndex(name);
            if (i >= 0) return i;
            for (var k = 0; k < mesh.blendShapeCount; k++)
                if (mesh.GetBlendShapeName(k).EndsWith("." + name)) return k;
            return -1;
        }

        public static string FullName(Mesh mesh, string name)
        {
            var i = Find(mesh, name);
            return i >= 0 ? mesh.GetBlendShapeName(i) : name;
        }
    }
}

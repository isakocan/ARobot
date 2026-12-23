using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Çarpışma bileşeni olmadan küp/dörtgen nesnesi. GameObject.CreatePrimitive collider da ekler; telefon derlemesinde
    /// fizik modülü kullanılmadığı için ayıklanıyor ve CreatePrimitive "MeshCollider doesn't exist" hatasıyla nesneyi
    /// yarım bırakıyordu (gölgeler ve kutular çizilmiyordu).
    /// </summary>
    public static class Ilkel
    {
        static Mesh _kup, _dortgen, _silindir, _kure;

        public static GameObject Yap(PrimitiveType tur, string ad, Transform ebeveyn = null)
        {
            var g = new GameObject(ad);
            if (ebeveyn != null) g.transform.SetParent(ebeveyn, false);
            var mf = g.AddComponent<MeshFilter>();
            mf.sharedMesh = tur switch
            {
                PrimitiveType.Quad => _dortgen != null ? _dortgen : (_dortgen = Resources.GetBuiltinResource<Mesh>("Quad.fbx")),
                PrimitiveType.Cylinder => _silindir != null ? _silindir : (_silindir = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx")),
                PrimitiveType.Sphere => _kure != null ? _kure : (_kure = Resources.GetBuiltinResource<Mesh>("Sphere.fbx")),
                _ => _kup != null ? _kup : (_kup = Resources.GetBuiltinResource<Mesh>("Cube.fbx")),
            };
            var r = g.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }
    }
}

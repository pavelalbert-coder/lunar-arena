namespace Lunar.Graphics
{
    using System.Collections.Generic;
    using UnityEngine;

    // Arena lifetime only. Imported assets and Unity primitive meshes are borrowed.
    // Register generated resources once, at creation, never by traversing renderers.
    internal sealed class RuntimeGraphics
    {
        private readonly List<Object> owned = new List<Object>();

        private T Own<T>(T resource) where T : Object
        {
            owned.Add(resource);
            return resource;
        }

        public Material Paint(Color color, bool glow = false) => Own(Workshop.Paint(color, glow));
        public Material FromShader(string name) => Own(new Material(Resources.Load<Shader>(name)));
        public Texture2D CreateTexture(int size) => Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
        public Mesh CreateMesh() => Own(new Mesh());

        public void Release()
        {
            foreach (var resource in owned)
                if (resource) Object.Destroy(resource);
            owned.Clear();
        }
    }
}

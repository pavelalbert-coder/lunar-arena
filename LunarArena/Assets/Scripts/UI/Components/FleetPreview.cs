using Lunar.Simulation;
namespace Lunar.Interface
{
    using UnityEngine;
    using UnityEngine.Rendering;

    // This renderer owns only menu meshes. No cameras, lights or objects enter the arena.
    internal sealed class FleetPreview
    {
        private readonly Mesh[] models = new Mesh[GameRules.ModelCount];
        private readonly Vector4[] badges = new Vector4[GameRules.ModelCount];
        private readonly RenderTexture[] cards = new RenderTexture[GameRules.ModelCount];
        private readonly CommandBuffer commands = new CommandBuffer { name = "Fleet turntable" };
        private readonly Material material = new Material(Resources.Load<Shader>("Fleet"));
        private readonly Mesh platter;
        private RenderTexture large;
        private double lastDraw = -1;
        private double start;

        internal FleetPreview()
        {
            platter = Load("Base", out _);
            var projection = Matrix4x4.Ortho(-4.05f,4.05f,-1.73f,3.67f,.1f,20);
            var view = Matrix4x4.Translate(new Vector3(0,0,-10))
                * Matrix4x4.Scale(new Vector3(1,1,-1)) * Matrix4x4.Rotate(Quaternion.Euler(-25,0,0));
            material.SetMatrix("_StudioVP", GL.GetGPUProjectionMatrix(projection,true)*view);
        }

        private static Mesh Load(string name, out Vector4 badge)
        {
            var asset = Resources.Load<TextAsset>("Fleet"+name);
            var bytes = asset.bytes;
            badge = new Vector4(System.BitConverter.ToSingle(bytes,0),System.BitConverter.ToSingle(bytes,4),
                System.BitConverter.ToSingle(bytes,8),0);
            int vertices = System.BitConverter.ToInt32(bytes,12);
            int indices = System.BitConverter.ToInt32(bytes,16);
            const int header = 20, stride = 20;
            if (header + stride*vertices + 4*indices != bytes.Length)
                throw new System.IO.InvalidDataException(asset.name);
            var mesh = new Mesh { name = asset.name };
            mesh.SetVertexBufferParams(vertices,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.SNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4));
            mesh.SetVertexBufferData(bytes,header,0,vertices*stride);
            mesh.SetIndexBufferParams(indices,IndexFormat.UInt32);
            mesh.SetIndexBufferData(bytes,header+vertices*stride,0,indices*4);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices));
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Resources.UnloadAsset(asset);
            return mesh;
        }

        internal void Draw(Rect area, int id, Color paint, int pattern, Texture emblem, bool compare)
        {
            if (Event.current.type != EventType.Repaint) return;
            double now = Time.unscaledTimeAsDouble;
            if (now-lastDraw > .75) start = now;
            lastDraw = now;
            float angle = 34 + (float)((now-start)%20)*18;
            if (!models[id]) models[id] = Load(Duel.Names[id], out badges[id]);
            ref var target = ref (compare ? ref cards[id] : ref large);
            if (!target)
            {
                int height = compare ? 288 : 720;
                target = new RenderTexture(height*3/2,height,24,RenderTextureFormat.ARGB32)
                    { name = "Display platform", filterMode = FilterMode.Bilinear, antiAliasing = 4 };
            }
            if (!target.IsCreated()) target.Create();
            material.SetColor("_Paint",paint);
            material.SetFloat("_Pattern",pattern);
            material.SetTexture("_Badge",emblem);
            material.SetVector("_Mark",badges[id]);
            var spin = Matrix4x4.Rotate(Quaternion.Euler(0,angle,0));
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true,true,Color.clear);
            commands.DrawMesh(platter,spin,material,0,0);
            commands.DrawMesh(models[id],spin,material,0,0);
            var previous = RenderTexture.active;
            try { Graphics.ExecuteCommandBuffer(commands); }
            finally { RenderTexture.active = previous; }
            GUI.DrawTexture(area,target,ScaleMode.ScaleAndCrop);
        }

        internal void Release()
        {
            commands.Release();
            Object.Destroy(material);
            Object.Destroy(platter);
            foreach (var mesh in models) if (mesh) Object.Destroy(mesh);
            foreach (var card in cards) if (card) Object.Destroy(card);
            if (large) Object.Destroy(large);
        }
    }
}

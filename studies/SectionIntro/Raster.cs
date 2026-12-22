using OpenTK.Graphics.OpenGL4;
using TotalFractal.Infrastructure;
using V = OpenTK.Mathematics.Vector3;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential)]
readonly record struct Spark(V Position, float Width, V Energy, float Kind);

sealed class Raster : IDisposable
{
    const string FullScreen = """
        #version 450 core
        void main(){
            vec2 p=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);
            gl_Position=vec4(p,0.,1.);
        }
        """;
    const string Points = """
        #version 450 core
        layout(location=0) in vec4 point;
        layout(location=1) in vec4 light;
        uniform vec2 size;
        uniform vec3 right, up, back, eye;
        uniform float lens;
        out vec3 color;
        flat out float kind;
        void main(){
            vec3 p=point.xyz-eye;
            float depth=-dot(p,back);
            vec2 xy=vec2(dot(p,right),dot(p,up))*lens;
            gl_Position=vec4(2.*xy*vec2(size.y/size.x,1.),(depth/25.-1.)*depth,depth);
            gl_PointSize=point.w*size.y/720.;
            color=light.xyz;
            kind=light.w;
        }
        """;

    readonly int w, h, ss, world, lights, post, buffer, vao, depth, fbo, screen, color, ldr;
    readonly byte[] pixels;
    readonly OffscreenContext context;
    public Raster(int width, int height, int supersample)
    {
        ss = supersample;
        w = width * ss; h = height * ss;
        pixels = new byte[width * height * 4];
        context = new(16, 16);
        Console.WriteLine(GL.GetString(StringName.Renderer));
        world = ProgramFor(FullScreen, "stage.glsl");
        lights = ProgramFor(Points, "light.glsl");
        post = ProgramFor(FullScreen, "post.glsl");
        vao = GL.GenVertexArray();
        GL.BindVertexArray(vao);
        buffer = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        for (int i = 0; i < 2; i++)
        {
            GL.EnableVertexAttribArray(i);
            GL.VertexAttribPointer(i, 4, VertexAttribPointerType.Float, false, 32, i * 16);
        }
        GL.Enable(EnableCap.ProgramPointSize);
        fbo = Target(SizedInternalFormat.Rgba16f, w, h, out color);
        depth = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depth);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, w, h);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, depth);
        CheckTarget();
        screen = Target(SizedInternalFormat.Rgba8, width, height, out ldr);
        CheckTarget();
    }
    static int Target(SizedInternalFormat fmt, int w, int h, out int texture)
    {
        int f = GL.GenFramebuffer();
        texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        int levels = fmt == SizedInternalFormat.Rgba8 ? 1 : 1 + (int)Math.Log2(Math.Max(w, h));
        GL.TexStorage2D(TextureTarget2d.Texture2D, levels, fmt, w, h);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, f);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, 0);
        return f;
    }
    static void CheckTarget()
    {
        if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
            throw new Exception("Incomplete target");
    }
    static int ProgramFor(string vs, string file)
    {
        var program = GL.CreateProgram();
        void Attach(ShaderType type, string code)
        {
            var id = GL.CreateShader(type);
            GL.ShaderSource(id, code);
            GL.CompileShader(id);
            GL.GetShader(id, ShaderParameter.CompileStatus, out int ok);
            if (ok == 0) throw new Exception(file + " " + GL.GetShaderInfoLog(id));
            GL.AttachShader(program, id);
            GL.DeleteShader(id);
        }
        Attach(ShaderType.VertexShader, vs);
        Attach(ShaderType.FragmentShader, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int good);
        if (good == 0) throw new Exception(GL.GetProgramInfoLog(program));
        return program;
    }

    public unsafe byte[] Draw(Study study, float time, List<Spark> points, OpenTK.Mathematics.Vector4[] waves)
    {
        var c = Camera.Shot(study, time);
        float scene = 1 - Ease.Ramp(18.5f, 24.4f, time);
        int current = 0;
        int Loc(string label) => GL.GetUniformLocation(current, label);
        void Vec(string name, V x) => GL.Uniform3(Loc(name), x);
        void Use(int prog)
        {
            current = prog;
            GL.UseProgram(prog);
            GL.Uniform2(Loc("size"), (float)w, (float)h);
            Vec("right", c.Right); Vec("up", c.Up); Vec("eye", c.Eye); Vec("back", c.Back);
            GL.Uniform1(Loc("lens"), c.Focal);
            GL.Uniform1(Loc("scene"), scene);
        }
        GL.Viewport(0, 0, w, h);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Always);
        Use(world);
        Vec("origin", study.Center); Vec("U", study.U); Vec("V", study.Up); Vec("N", study.N);
        GL.Uniform1(Loc("time"), time);
        // Only scale the visible spheres. Preserve the integration's clearance check.
        GL.Uniform1(Loc("radius"), study.Radius * (study.Opening ? .3f : 1f));
        GL.Uniform1(Loc("extent"), study.Half);
        GL.Uniform1(Loc("grid"), 1 - Ease.Ramp(23, 28, time));
        float reveal = study.Opening ? Ease.Ramp(3.1f, 5.1f, time) : Ease.Ramp(.95f, 3.05f, time);
        GL.Uniform1(Loc("reveal"), reveal * 1.17f);
        GL.Uniform1(Loc("variant"), study.Id);
        for (int j = 0; j < 3; j++) Vec($"planets[{j}]", Study.Point(Orbit.Field.Bodies[j].Q));
        for (int j = 0; j < waves.Length; j++) GL.Uniform4(Loc($"wave[{j}]"), waves[j]);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);

        GL.DepthFunc(DepthFunction.Lequal);
        GL.DepthMask(false);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.One, BlendingFactor.One);
        Use(lights);
        fixed (Spark* ptr = CollectionsMarshal.AsSpan(points))
            GL.BufferData(BufferTarget.ArrayBuffer, points.Count * sizeof(Spark), (IntPtr)ptr, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Points, 0, points.Count);
        GL.Disable(EnableCap.Blend);
        GL.DepthMask(true);
        GL.Disable(EnableCap.DepthTest);
        GL.Viewport(0, 0, w / ss, h / ss);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, screen);
        GL.BindTexture(TextureTarget.Texture2D, color);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        Use(post);
        GL.Uniform1(Loc("hdr"), 0);
        GL.Uniform1(Loc("supersample"), (float)ss);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.ReadPixels(0, 0, w / ss, h / ss, PixelFormat.Bgra, PixelType.UnsignedByte, pixels);
        var err = GL.GetError();
        if (err != ErrorCode.NoError) throw new Exception(err.ToString());
        return pixels;
    }
    public void Dispose()
    {
        GL.DeleteBuffer(buffer);
        GL.DeleteVertexArray(vao);
        GL.DeleteFramebuffer(fbo); GL.DeleteFramebuffer(screen);
        GL.DeleteTexture(color); GL.DeleteTexture(ldr);
        GL.DeleteRenderbuffer(depth);
        GL.DeleteProgram(world); GL.DeleteProgram(lights); GL.DeleteProgram(post);
        context.Dispose();
    }
}

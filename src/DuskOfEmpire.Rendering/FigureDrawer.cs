using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DuskOfEmpire.Core.Ecs;
using DuskOfEmpire.Core.Map;
using DuskOfEmpire.Core.Math;
using DuskOfEmpire.Core.Sim;
using SimVec2 = System.Numerics.Vector2;

namespace DuskOfEmpire.Rendering;

public sealed class FigureDrawer : IDisposable
{
    static FigureDrawer()
    {
        var laid = OnShot(new PartPose(0.55f, -0.16f, 0.09f, -40f, 5f));
        if (laid.Y != 0f || laid.Yaw != -90f || MathF.Abs(laid.X - 0.55f) > 0.001f)
            throw new InvalidOperationException("the barrel left the shot axis");
        if (DepthOrder(0, -6f, 0, -2f) <= 0 || DepthOrder(0, -2f, 0, -6f) >= 0)
            throw new InvalidOperationException("the trunk in the walk layer sorted by the screen edge");
        if (DepthOrder(1, 8f, 0, -2f) <= 0)
            throw new InvalidOperationException("the crown stayed behind the body");
        var here = Aabb.FromCenter(new SimVec2(2f, -6f), new SimVec2(0.4f, 0.4f));
        var away = Aabb.FromCenter(new SimVec2(7f, -7f), new SimVec2(0.4f, 0.4f));
        if (HeldBody(MemoryRules.Unseen) || HeldBody(MemoryRules.Light) || HeldBody(MemoryRules.Gone) || !HeldBody(MemoryRules.Clear))
            throw new InvalidOperationException("a living enemy outside the sector was drawn");
        if (SoftBody(MemoryRules.Clear) || !SoftBody(MemoryRules.Light) || !SoftBody(MemoryRules.Gone))
            throw new InvalidOperationException("the remembered body outside the cone stayed sharp");
        if (!HidesThis(true, here, new SimVec2(2f, -6f)) || HidesThis(true, away, new SimVec2(2f, -6f)))
            throw new InvalidOperationException("one trunk hid every crown");
        if (HidesThis(true, here, new SimVec2(6f, -2f)))
            throw new InvalidOperationException("the crown hid before the player entered");
        if (ClipSlot("rifle-arms") != "body" || ClipSlot("rifle-body") != "body")
            throw new InvalidOperationException("the rifle arms took the pistol offset");
        NpcClip(NpcKind.Womb, 0, false, true, 0f, 0f, NpcRules.ApproachMps, 0f, NpcRules.WombHealth, true, false, out var birth, out _);
        if (birth != "роды")
            throw new InvalidOperationException("the womb tick did not open the birth clip");
        NpcClip(NpcKind.Wailer, -1, false, true, 0f, 0f, NpcRules.ApproachMps, 1f, NpcRules.WailerHealth - 1, true, false, out var chase, out _);
        if (chase != "преследование")
            throw new InvalidOperationException("the hurt wailer did not keep the chase clip");
        NpcClip(NpcKind.Stalker, -1, false, true, 0f, 0f, NpcRules.ApproachMps * 3f, 1f, NpcRules.StalkerHealth - 1, true, false, out var flee, out _);
        if (flee != "бегство")
            throw new InvalidOperationException("the stalker burst did not lengthen the step");
        NpcClip(NpcKind.Modest, -1, false, false, 0f, 0f, NpcRules.ModestMps, 0f, NpcRules.ModestHealth, true, true, out var point, out _);
        if (point != "указание")
            throw new InvalidOperationException("the point clip shared the strike");
    }

    private static readonly string[] Human = ["legs", "pelvis", "chest", "arms", "head"];
    private static readonly string[] StripFile = ["scar", "stitch", "boil", "socket", "bone", "cheek"];
    private static readonly string[] StripSlot = ["head", "chest", "arms"];

    private readonly GraphicsDevice _device;
    private readonly ArtLibrary _art;
    private readonly BasicEffect _effect;
    private Effect? _softFx;
    private Matrix _viewProj;
    private bool _soft;
    private readonly List<Stamp> _stamps = new();
    private readonly VertexPositionColorTexture[] _quad = new VertexPositionColorTexture[4];
    private readonly short[] _quadIndex = [0, 1, 2, 0, 2, 3];
    private bool _travelReady;
    private float _playerTravel;
    private float _cloakFit = -1f;
    private float _stainFit = -1f;
    private float _bodySpan = -1f;
    private float _length = 1f;
    private int _order;
    private readonly List<Aabb> _occluders = new();
    private IReadOnlyList<Aabb> _blocks = Array.Empty<Aabb>();
    private Glow _lantern;
    private Glow _lamp;
    private Glow _street;

    public FigureDrawer(GraphicsDevice device, ArtLibrary art)
    {
        _device = device;
        _art = art;
        _effect = new BasicEffect(device)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
            TextureEnabled = true,
        };
    }

    public void Bind(Effect soft)
    {
        _softFx = soft ?? throw new ArgumentNullException(nameof(soft));
        if (_softFx.Techniques["Sprite"] is null)
            throw new InvalidOperationException("the body blur is missing");
    }

    public void Draw(in RenderContext ctx, Camera2D camera)
    {
        var width = _device.Viewport.Width;
        var height = _device.Viewport.Height;
        if (width <= 0 || height <= 0)
            return;

        _occluders.Clear();
        var blocks = ctx.Blocks;
        if (blocks != null)
        {
            for (var i = 0; i < blocks.Count; i++)
                _occluders.Add(blocks[i]);
        }

        AppendBases(_occluders);
        _blocks = _occluders;
        _lantern = ctx.LampOn
            ? Shade.Lantern(ctx.PlayerPosition, ctx.PlayerFacingRadians, ctx.StanceRangeM, ctx.StanceHalfAngleDeg)
            : default;
        _lamp = Shade.Lamp(ctx.StanceRangeM);
        _street = Shade.Street(ctx.StanceRangeM);
        _stamps.Clear();
        _order = 0;
        _soft = false;
        var moving = false;
        if (_travelReady)
            moving = MathF.Abs(ctx.PlayerTravel - _playerTravel) > 0.0001f;
        _travelReady = true;
        _playerTravel = ctx.PlayerTravel;
        if (ctx.PlayerPresent)
        {
            PlayerClip(ctx, moving, out var name, out var phase);
            DrawFolder("player", name, phase, ctx.PlayerPosition, ctx.PlayerFacingRadians, ctx.PlayerFacingRadians, default, ctx.Weapon, Color.White, true, ctx.PlayerMoveRadians);
        }

        var bodies = ctx.Bodies;
        for (var i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            var stage = ctx.Memory.StageAt(body.Position);
            if (!HeldBody(stage) || UnderRoof(ctx, body.Position))
                continue;
            // shortcut: travel stays after a stop, so the step pose holds until the next clip
            _soft = SoftBody(stage);
            NpcClip(body.Kind, body.Clip, body.Flashing, body.Travel > 0f, body.ClipTime, body.FlashTime, body.Speed, body.Travel, body.Health, ctx.PlayerPresent, false, out var name, out var phase);
            DrawFolder(Folder(body.Kind), name, phase, body.Position, body.FacingRadians, body.FacingRadians, body.Look, body.Look.Weapon, _soft ? BodyTint(stage) : Color.White, false, body.FacingRadians);
            _soft = false;
        }

        if (ctx.Memory.HasPhantom)
        {
            var at = ctx.Memory.PhantomPosition;
            var stage = ctx.Memory.StageAt(at);
            if (!ctx.Memory.PhantomHidden && stage != MemoryRules.Clear && !UnderRoof(ctx, at))
            {
                _soft = true;
                NpcClip(NpcKind.Zombie, ctx.Memory.PhantomClip, false, ctx.Memory.PhantomSwing, ctx.Memory.PhantomClipTime, 0f, NpcRules.ApproachMps, ctx.Memory.PhantomSwing ? 0.2f : 0f, NpcRules.ZombieHealth, false, false, out var name, out var phase);
                DrawFolder("zombie", name, phase, at, ctx.Memory.PhantomFacing, ctx.Memory.PhantomFacing, PhantomLook(ctx), 0, BodyTint(stage), false, ctx.Memory.PhantomFacing);
                _soft = false;
            }
        }

        if (ctx.CabinetHalf.X > 0f && !UnderRoof(ctx, ctx.Cabinet))
        {
            var stage = ctx.Memory.StageAt(ctx.Cabinet);
            _soft = stage != MemoryRules.Clear;
            DrawCabinet(ctx.Cabinet, _soft ? BodyTint(stage) : Color.White);
            _soft = false;
        }

        if (!UnderRoof(ctx, Shade.TableAt))
        {
            var tableStage = ctx.Memory.StageAt(Shade.TableAt);
            _soft = tableStage != MemoryRules.Clear;
            DrawTable(_soft ? BodyTint(tableStage) : Color.White);
            _soft = false;
        }

        DrawProps(ctx);
        if (_stamps.Count == 0)
            return;

        _stamps.Sort(static (a, b) =>
        {
            var far = DepthOrder(a.Layer, a.Depth, b.Layer, b.Depth);
            return far != 0 ? far : a.Order.CompareTo(b.Order);
        });

        var pixels = MathF.Min(width, height) / camera.ViewSpanM;
        var cam = camera.Position;
        _effect.View = Matrix.CreateLookAt(new Vector3(cam.X, cam.Y, 12f), new Vector3(cam.X, cam.Y, 0f), Vector3.UnitY);
        _effect.Projection = Matrix.CreateOrthographic(width / pixels, height / pixels, 0.1f, 40f);
        _effect.World = Matrix.Identity;
        _viewProj = _effect.World * _effect.View * _effect.Projection;
        _device.BlendState = BlendState.AlphaBlend;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.None;
        _device.SamplerStates[0] = SamplerState.PointClamp;
        for (var i = 0; i < _stamps.Count; i++)
            Submit(_stamps[i]);
    }

    public void Dispose() => _effect.Dispose();

    private static bool UnderRoof(in RenderContext ctx, SimVec2 point) =>
        HouseView.RoofCovers(ctx.Houses, point, ctx.PlayerPosition, ctx.RoofHideRadiusM);

    private void DrawCabinet(SimVec2 pos, Color tint)
    {
        DrawPart("cabinet", "body", 0, null, 0, 0, pos, 0f, tint);
        DrawPart("cabinet", "door", 0, null, 0, 0, pos, 0f, tint);
        DrawPart("cabinet", "door", 1, null, 0, 1, pos, 0f, tint);
        DrawPart("cabinet", "cornice", 0, null, 0, 0, pos, 0f, tint);
    }

    private void DrawFolder(
        string folder,
        string? clipName,
        float phase,
        SimVec2 pos,
        float facing,
        float gaze,
        FigureLook look,
        int weapon,
        Color tint,
        bool player,
        float stride)
    {
        _length = player ? BodySpan() : 1f;
        var legs = player ? stride : facing;
        var clip = clipName == null ? null : _art.OpenClip(folder, clipName, true);
        var frame = clip == null ? 0 : ClipSet.Frame(clip.Frames, phase);
        if (player)
        {
            var rifle = weapon == 0 && _art.Open("player/rifle-body/0.png") != null;
            if (rifle)
            {
                DrawPlayerLegs(folder, clip, frame, pos, legs, tint);
                if (_art.Open("player/rifle-cloak/0.png") != null)
                    DrawPart(folder, "rifle-cloak", 0, clip, frame, 0, pos, facing, tint);
                else
                    DrawPart(folder, "cloak", 0, clip, frame, 0, pos, facing, tint, CloakFit());
                DrawPart(folder, "rifle-body", 0, clip, frame, 0, pos, facing, tint);
                DrawPart(folder, "rifle-arms", 0, clip, frame, 0, pos, facing, tint);
                DrawPlayerHead(folder, clip, frame, pos, facing, gaze, tint);
                return;
            }

            DrawPlayerLegs(folder, clip, frame, pos, legs, tint);
            DrawPart(folder, "cloak", 0, clip, frame, 0, pos, facing, tint, CloakFit());
            DrawPart(folder, "body", 0, clip, frame, 0, pos, facing, tint);
            DrawPart(folder, "arms", 0, clip, frame, 0, pos, facing, tint);
            DrawPlayerHead(folder, clip, frame, pos, facing, gaze, tint);
            DrawPart(folder, "weapon", weapon, clip, frame, 0, pos, facing, tint);
            return;
        }

        if (folder == "crab")
        {
            DrawPart(folder, "body", 0, clip, frame, 0, pos, facing, tint);
            DrawPart(folder, "legs", 0, clip, frame, 0, pos, facing, tint);
            return;
        }

        if (folder == "barrel")
        {
            var spilled = clip != null && clip.Try(frame, "stain", out _);
            if (!spilled || clip != null && clip.Try(frame, "body", out _))
                DrawPart(folder, "body", 0, clip, frame, 0, pos, facing, tint);
            if (spilled)
                DrawPart(folder, "stain", 0, clip, frame, 0, pos, facing, tint, StainFit());
            return;
        }

        if (folder is "modest" or "wailer")
            DrawPart(folder, "cloak", 0, clip, frame, 0, pos, facing, tint);
        for (var i = 0; i < Human.Length; i++)
        {
            var index = look.Slot(Human[i]);
            if (folder == "beast" && Human[i] == "arms" && clipName == "сведение" && frame >= 1)
                index = 1;
            // the cloak already paints the hand over the face; the arms file is the pointing hand
            if (folder == "modest" && Human[i] == "arms" && clipName != "указание")
                continue;
            DrawPart(folder, Human[i], index, clip, frame, 0, pos, facing, tint);
        }
        if (folder == "hunter")
            DrawPart(folder, "weapon", weapon, clip, frame, 0, pos, facing, tint);
        if (folder == "herder")
            DrawPart(folder, "bone", 0, clip, frame, 0, pos, facing, tint);
        if (folder == "womb")
        {
            DrawPart(folder, "pelvis", look.Slot("pelvis"), clip, frame, 0, pos, facing, tint);
            DrawPart(folder, "head", look.Slot("head"), clip, frame, 0, pos, facing, tint);
        }
        if (clip != null && clip.Try(frame, "crab", out var spawned))
        {
            var crab = _art.Open(ArtLibrary.FileOf("crab", "body", 0));
            if (crab != null)
                Push(crab, spawned, pos, facing, tint);
        }
        var strips = look.StripCount;
        if (strips > 3)
            strips = 3;
        for (var i = 0; i < strips; i++)
        {
            var kind = i == 0 ? look.Strip0 : i == 1 ? look.Strip1 : look.Strip2;
            if (kind >= StripFile.Length)
                continue;
            var slot = StripSlot[i];
            var tex = _art.Open($"npc/strips/{StripFile[kind]}-0.png");
            if (tex == null)
                continue;
            var pose = PoseOf(folder, slot, look.Slot(slot), clip, frame, 0, tex);
            pose = new PartPose(pose.X, pose.Y + 0.05f * (i + 1), pose.Z, pose.Yaw, pose.Pitch);
            Push(tex, pose, pos, facing, tint);
        }
    }

    public void AppendBases(List<Aabb> into)
    {
        var boxes = StreetBases.Boxes;
        for (var i = 0; i < boxes.Length; i++)
            into.Add(boxes[i]);
    }

    private void DrawProps(in RenderContext ctx)
    {
        var pieces = StreetBases.All;
        for (var i = 0; i < pieces.Length; i++)
        {
            var prop = pieces[i];
            if (UnderRoof(ctx, prop.At))
                continue;
            var stage = ctx.Memory.StageAt(prop.At);
            var tint = Tint(stage);
            var basis = _art.Open(prop.Basis);
            if (basis != null)
                Push(basis, new PartPose(0f, 0f, 0f, 0f, 0f), prop.At, 0f, tint);
            var crown = _art.Open(prop.Crown);
            if (crown == null || basis != null && HidesThis(ctx.PlayerPresent, StreetBases.Paint(prop.Crown, prop.At), ctx.PlayerPosition))
                continue;
            Push(crown, new PartPose(0f, 0f, 0f, 0f, 0f), prop.At, 0f, tint, 1);
        }
    }

    private static bool HidesThis(bool present, Aabb footprint, SimVec2 player) =>
        present && footprint.Contains(player);

    private void DrawTable(Color tint)
    {
        var at = Shade.TableAt;
        DrawPart("table", "body", 0, null, 0, 0, at, 0f, tint);
        DrawPart("table", "item", 0, null, 0, 0, at + new SimVec2(0.35f, 0.12f), 0f, tint);
        DrawPart("table", "item", 1, null, 0, 0, at + new SimVec2(-0.22f, 0.16f), 0f, tint);
        DrawPart("table", "item", 2, null, 0, 0, at + new SimVec2(0.08f, -0.2f), 0f, tint);
    }

    // the outer fur covers the hood cut and stays with the coat; only the crown inside the opening turns
    private void DrawPlayerHead(string folder, ClipSet? clip, int frame, SimVec2 pos, float facing, float gaze, Color tint)
    {
        DrawPart(folder, "head", 0, clip, frame, 0, pos, facing, tint, fit: 1.35f);
        DrawPart(folder, "head", 0, clip, frame, 0, pos, facing, tint, fit: 0.55f, spin: GazeSpin(gaze, facing));
    }

    // the legs file paints both boots; a step places each boot on its own side of the body
    private void DrawPlayerLegs(string folder, ClipSet? clip, int frame, SimVec2 pos, float facing, Color tint)
    {
        var tex = _art.Open(ArtLibrary.FileOf(folder, "legs", 0));
        if (tex == null)
            return;
        if (clip != null && clip.Try(frame, "leg-l", out var left) && clip.Try(frame, "leg-r", out var right))
        {
            Push(tex, left, pos, facing, tint, u0: 0f, u1: 0.5f, cropCenter: true);
            Push(tex, right, pos, facing, tint, u0: 0.5f, u1: 1f, cropCenter: true);
            return;
        }

        var pair = PoseOf(folder, "legs", 0, clip, frame, 0, tex);
        Push(tex, pair, pos, facing, tint, u0: 0f, u1: 0.5f);
        Push(tex, pair, pos, facing, tint, u0: 0.5f, u1: 1f);
    }

    private void DrawPart(
        string folder,
        string slot,
        int index,
        ClipSet? clip,
        int frame,
        int variant,
        SimVec2 pos,
        float facing,
        Color tint,
        float fit = 1f,
        float along = 0f,
        float spin = 0f,
        float side = 0f)
    {
        var tex = _art.Open(ArtLibrary.FileOf(folder, slot, index));
        if (tex == null && index != 0 && slot.StartsWith("rifle-", StringComparison.Ordinal))
            tex = _art.Open(ArtLibrary.FileOf(folder, slot, 0));
        if (tex == null)
            return;
        var pose = PoseOf(folder, slot, index, clip, frame, variant, tex);
        // rifle parts share the body origin the artist painted; the pistol arms offset is not that origin
        if (slot.StartsWith("rifle-", StringComparison.Ordinal))
            pose = Delta(folder, slot, pose);

        if (along != 0f)
            pose = new PartPose(pose.X + along, pose.Y, pose.Z, pose.Yaw, pose.Pitch);
        if (side != 0f)
            pose = new PartPose(pose.X, pose.Y + side, pose.Z, pose.Yaw, pose.Pitch);
        if (spin != 0f)
            pose = new PartPose(pose.X, pose.Y, pose.Z, pose.Yaw + spin, pose.Pitch);
        if (slot == "weapon")
        {
            // clip X travels along the barrel; the stock stays on the shot axis
            var slide = 0f;
            if (clip != null && clip.Try(0, slot, out var origin))
                slide = pose.X - origin.X;
            pose = OnShot(pose);
            var stock = tex.Width / ArtLibrary.PixelsPerMeter * 0.5f;
            pose = new PartPose(stock + 0.32f + slide, 0f, pose.Z, pose.Yaw, pose.Pitch);
        }

        Push(tex, pose, pos, facing, tint, 0, fit);
    }

    private PartPose Delta(string folder, string slot, PartPose pose)
    {
        var rest = _art.RestClip(folder);
        if (rest == null || !rest.Try(0, ClipSlot(slot), out var origin))
            return pose;
        return new PartPose(pose.X - origin.X, pose.Y - origin.Y, pose.Z, pose.Yaw - origin.Yaw, pose.Pitch - origin.Pitch);
    }

    // the cloak file is wider than the painted body; fit it to that body so the coat is not a bush
    private float BodySpan()
    {
        if (_bodySpan > 0f)
            return _bodySpan;
        var body = _art.Open("player/body/0.png");
        if (body == null || body.Height < 1)
            return _bodySpan = 1f;
        return _bodySpan = body.Width / (float)body.Height;
    }

    private float StainFit()
    {
        if (_stainFit >= 0f)
            return _stainFit;
        var stain = _art.Open("barrel/stain/0.png");
        var px = stain == null ? 0 : OpaqueSpan(stain);
        return _stainFit = px < 1 ? 1f : 3f / (px / ArtLibrary.PixelsPerMeter);
    }

    private float CloakFit()
    {
        if (_cloakFit >= 0f)
            return _cloakFit;
        var body = _art.Open("player/body/0.png");
        var cloak = _art.Open("player/cloak/0.png");
        if (body == null || cloak == null)
            return _cloakFit = 1f;
        var bodySpan = OpaqueSpan(body);
        var cloakSpan = OpaqueSpan(cloak);
        if (bodySpan < 1 || cloakSpan <= bodySpan)
            return _cloakFit = 1f;
        return _cloakFit = bodySpan / (float)cloakSpan;
    }

    private static int OpaqueSpan(Texture2D texture)
    {
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        var min = texture.Width;
        var max = -1;
        for (var i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].A < 16)
                continue;
            var x = i % texture.Width;
            if (x < min)
                min = x;
            if (x > max)
                max = x;
        }

        return max < 0 ? 0 : max - min + 1;
    }

    private static string ClipSlot(string slot) => slot switch
    {
        "rifle-body" or "rifle-arms" => "body",
        "rifle-cloak" => "cloak",
        _ => slot,
    };

    // the hood stays on the body; only the head sprite turns toward the gaze
    private static float GazeSpin(float gaze, float facing)
    {
        var delta = gaze - facing;
        delta = MathF.Atan2(MathF.Sin(delta), MathF.Cos(delta));
        return delta * (180f / MathF.PI);
    }

    // the barrel art lies across the file; yaw -90 puts that length on the shot axis
    private static PartPose OnShot(PartPose pose) => new(pose.X, 0f, pose.Z, -90f, 0f);

    private PartPose PoseOf(string folder, string slot, int index, ClipSet? clip, int frame, int variant, Texture2D tex)
    {
        var key = ClipSlot(slot);
        if (clip != null && clip.Try(frame, key, out var posed))
            return posed;
        var rest = _art.RestClip(folder);
        if (rest != null && rest.Try(0, key, out posed))
            return posed;
        var h = tex.Height / ArtLibrary.PixelsPerMeter;
        if (slot == "door")
            return new PartPose(0.06f, variant == 0 ? -0.25f : 0.25f, h * 0.5f, 0f, 0f);
        if (slot == "cornice")
        {
            var body = _art.Open(ArtLibrary.FileOf(folder, "body", 0));
            var top = body == null ? 2.14f : body.Height / ArtLibrary.PixelsPerMeter;
            return new PartPose(0f, 0f, top + h * 0.5f, 0f, 0f);
        }

        if (slot == "weapon")
            return new PartPose(0.42f, index == 0 ? 0.04f : -0.04f, 1.20f, -90f, 0f);
        return new PartPose(0f, 0f, h * 0.5f, 0f, 0f);
    }

    private void Push(
        Texture2D tex,
        PartPose pose,
        SimVec2 pos,
        float facing,
        Color tint,
        int layer = 0,
        float fit = 1f,
        float u0 = 0f,
        float u1 = 1f,
        bool cropCenter = false)
    {
        var hw = tex.Width / ArtLibrary.PixelsPerMeter * 0.5f * fit;
        var hh = tex.Height / ArtLibrary.PixelsPerMeter * 0.5f * fit * _length;
        var iy0 = cropCenter ? -hw * (u1 - u0) : (u0 - 0.5f) * 2f * hw;
        var iy1 = cropCenter ? hw * (u1 - u0) : (u1 - 0.5f) * 2f * hw;
        var facingDir = new SimVec2(MathF.Cos(facing), MathF.Sin(facing));
        var yaw = Matrix.CreateRotationZ(MathHelper.ToRadians(pose.Yaw));
        var sideAxis = new SimVec2(-facingDir.Y, facingDir.X);
        // part pitch shortens that part in plan; the frame tilt is not in the clip
        var pitchScale = MathF.Cos(MathHelper.ToRadians(pose.Pitch));

        SimVec2 Place(float ix, float iy)
        {
            var spun = Vector3.Transform(new Vector3(ix * pitchScale, iy, 0f), yaw);
            spun.X += pose.X;
            spun.Y += pose.Y;
            return pos + facingDir * spun.X + sideAxis * spun.Y;
        }

        var a = Place(hh, iy0);
        var b = Place(hh, iy1);
        var c = Place(-hh, iy1);
        var d = Place(-hh, iy0);
        Color lit;
        Color shade;
        SimVec2 toward;
        bool hard;
        if (_soft)
        {
            lit = tint;
            shade = tint;
            toward = new SimVec2(0f, 1f);
            hard = true;
        }
        else
            Light(pos, tint, out lit, out shade, out toward, out hard);
        _stamps.Add(new Stamp(tex, a, b, c, d, lit, shade, toward, hard, pos.Y, layer, _order++, _soft, u0, u1));
    }

    private void Light(SimVec2 pos, Color tint, out Color lit, out Color shade, out SimVec2 toward, out bool hard)
    {
        var found = false;
        var glow = _lamp;
        if (Shade.Reaches(_lantern, pos, _blocks))
        {
            glow = _lantern;
            found = true;
        }
        else if (Shade.Reaches(_street, pos, _blocks))
        {
            glow = _street;
            found = true;
        }
        else if (Shade.Reaches(_lamp, pos, _blocks))
            found = true;

        if (!found)
        {
            lit = tint;
            shade = tint;
            toward = new SimVec2(0f, 1f);
            hard = true;
            return;
        }

        var delta = glow.Origin - pos;
        var length = delta.Length();
        toward = length > 0.0001f ? delta / length : new SimVec2(0f, 1f);
        hard = glow.Hard;
        lit = glow.Strong ? tint : Color.Lerp(tint, new Color(120, 112, 104), 0.55f);
        shade = glow.Hard ? Color.Lerp(tint, Color.Black, glow.Strong ? 0.42f : 0.22f) : Color.Lerp(tint, Color.Black, 0.28f);
    }

    private void Submit(Stamp stamp)
    {
        Color At(SimVec2 point)
        {
            var along = (point.X - stamp.Center.X) * stamp.Toward.X + (point.Y - stamp.Center.Y) * stamp.Toward.Y;
            var share = stamp.Hard
                ? along >= 0f ? 1f : 0f
                : global::System.Math.Clamp(0.55f + along / 0.8f, 0.35f, 1f);
            return Color.Lerp(stamp.Shade, stamp.Lit, share);
        }

        _quad[0] = new VertexPositionColorTexture(new Vector3(stamp.A.X, stamp.A.Y, 0f), At(stamp.A), new Vector2(stamp.U0, 0f));
        _quad[1] = new VertexPositionColorTexture(new Vector3(stamp.B.X, stamp.B.Y, 0f), At(stamp.B), new Vector2(stamp.U1, 0f));
        _quad[2] = new VertexPositionColorTexture(new Vector3(stamp.C.X, stamp.C.Y, 0f), At(stamp.C), new Vector2(stamp.U1, 1f));
        _quad[3] = new VertexPositionColorTexture(new Vector3(stamp.D.X, stamp.D.Y, 0f), At(stamp.D), new Vector2(stamp.U0, 1f));
        if (stamp.Soft)
            ApplyBlur(stamp.Texture);
        else
        {
            _effect.Texture = stamp.Texture;
            _effect.CurrentTechnique.Passes[0].Apply();
        }

        _device.SamplerStates[0] = SamplerState.PointClamp;
        _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _quad, 0, 4, _quadIndex, 0, 2);
    }

    private void ApplyBlur(Texture2D texture)
    {
        var fx = _softFx ?? throw new InvalidOperationException("the body blur is missing");
        var transform = fx.Parameters["MatrixTransform"];
        var pixel = fx.Parameters["PixelSize"];
        var radius = fx.Parameters["BlurTexels"];
        var premul = fx.Parameters["PremulTap"];
        var image = fx.Parameters["Texture"];
        var sprite = fx.Techniques["Sprite"];
        if (transform == null || pixel == null || radius == null || premul == null || image == null || sprite == null)
            throw new InvalidOperationException("the body blur is missing");
        var span = texture.Width < texture.Height ? texture.Width : texture.Height;
        transform.SetValue(_viewProj);
        pixel.SetValue(new Vector2(1f / texture.Width, 1f / texture.Height));
        radius.SetValue(span * 0.14f);
        premul.SetValue(1f);
        image.SetValue(texture);
        fx.CurrentTechnique = sprite;
        sprite.Passes[0].Apply();
    }

    private static FigureLook PhantomLook(in RenderContext ctx)
    {
        var bodies = ctx.Bodies;
        for (var i = 0; i < bodies.Count; i++)
        {
            if (bodies[i].Kind == NpcKind.Zombie)
                return bodies[i].Look;
        }

        return ctx.Memory.PhantomLook;
    }

    private static void PlayerClip(in RenderContext ctx, bool moving, out string name, out float phase)
    {
        if (ctx.PlayerDown > 0f)
        {
            name = "падение";
            phase = NpcRules.DownSec <= 0f ? 0f : (NpcRules.DownSec - ctx.PlayerDown) / NpcRules.DownSec;
            return;
        }

        if (ctx.PlayerRise > 0f)
        {
            name = "вставание";
            phase = NpcRules.RiseSec <= 0f ? 0f : (NpcRules.RiseSec - ctx.PlayerRise) / NpcRules.RiseSec;
            return;
        }

        if (ctx.PlayerKicking)
        {
            name = "пинок";
            phase = Unit(ctx.PlayerKickTime);
            return;
        }

        if (ctx.PlayerFlashing)
        {
            name = ctx.Weapon == 0 ? "вспышка-помпы" : "вспышка-стрелка";
            phase = Unit(ctx.PlayerFlashTime);
            return;
        }

        if (moving)
        {
            name = "шаг";
            phase = TravelPhase(ctx.MoveSpeedMps, ctx.PlayerTravel);
            return;
        }

        name = "покой";
        phase = 0f;
    }

    private static void NpcClip(
        NpcKind kind,
        int clip,
        bool flashing,
        bool moving,
        float clipTime,
        float flashTime,
        float speed,
        float travel,
        int health,
        bool sourceAlive,
        bool pointing,
        out string? name,
        out float phase)
    {
        if (kind == NpcKind.Womb && clip >= 0)
        {
            name = "роды";
            phase = Unit(clipTime);
            return;
        }

        if (kind == NpcKind.Beast && clip == 0)
        {
            name = "разведение";
            phase = Unit(clipTime);
            return;
        }

        if (kind == NpcKind.Beast && clip >= 1)
        {
            name = "сведение";
            phase = Unit(clipTime);
            return;
        }

        if (kind == NpcKind.Modest && pointing)
        {
            name = "указание";
            phase = Unit(clipTime);
            return;
        }

        if ((kind == NpcKind.Zombie || kind == NpcKind.Modest) && clip >= 0)
        {
            name = "удар";
            phase = Unit(clipTime);
            return;
        }

        if (kind == NpcKind.Hunter && flashing)
        {
            name = "вспышка";
            phase = Unit(flashTime);
            return;
        }

        if ((kind is NpcKind.Wailer or NpcKind.RoamingWailer) && moving && sourceAlive && health < NpcRules.WailerHealth)
        {
            name = "преследование";
            phase = TravelPhase(speed, travel);
            return;
        }

        if (kind == NpcKind.Stalker && moving && speed > NpcRules.ApproachMps)
        {
            name = "бегство";
            phase = TravelPhase(speed, travel);
            return;
        }

        if (moving)
        {
            name = kind == NpcKind.Crab ? "бег" : "шаг";
            phase = TravelPhase(speed, travel);
            return;
        }

        name = null;
        phase = 0f;
    }

    // one step cycle is 1/MaxCycles; ClipSec stays the hit clock and does not set this length
    private static float Unit(float time)
    {
        var phase = time * FrameRules.MaxCycles;
        if (phase < 0f)
            return 0f;
        return phase > 0.999f ? 0.999f : phase;
    }

    // walk layer sorts by world Y; a crown is always nearer than the body, including at the edge
    private static int DepthOrder(int layerA, float yA, int layerB, float yB)
    {
        var layer = layerA.CompareTo(layerB);
        return layer != 0 ? layer : yB.CompareTo(yA);
    }

    private static float TravelPhase(float speed, float travel)
    {
        var stride = FrameRules.Stride(speed);
        if (stride <= 0.001f)
            return 0f;
        var phase = travel / stride % 1f;
        return phase < 0f ? phase + 1f : phase;
    }

    private static string Folder(NpcKind kind) => kind switch
    {
        NpcKind.RoamingWailer or NpcKind.Wailer => "wailer",
        NpcKind.Womb => "womb",
        NpcKind.Modest => "modest",
        NpcKind.Stalker => "stalker",
        NpcKind.Herder => "herder",
        NpcKind.Hunter => "hunter",
        NpcKind.Barrel => "barrel",
        NpcKind.Crab => "crab",
        NpcKind.Beast => "beast",
        _ => "zombie",
    };

    private static Color Tint(int stage)
    {
        FrameRules.MemoryTint(stage, false, out var fog, out var dark);
        var mixed = Color.Lerp(Color.White, new Color(150, 156, 160), fog);
        return Color.Lerp(mixed, Color.Black, dark);
    }

    private static Color BodyTint(int stage) =>
        Color.Lerp(Color.White, Color.Black, FrameRules.BodyDark(stage));

    private static bool HeldBody(int stage) => stage == MemoryRules.Clear;

    private static bool SoftBody(int stage) => stage != MemoryRules.Clear && stage != MemoryRules.Unseen;

    private readonly struct Stamp
    {
        public Stamp(
            Texture2D texture,
            SimVec2 a,
            SimVec2 b,
            SimVec2 c,
            SimVec2 d,
            Color lit,
            Color shade,
            SimVec2 toward,
            bool hard,
            float depth,
            int layer,
            int order,
            bool soft,
            float u0 = 0f,
            float u1 = 1f)
        {
            Texture = texture;
            A = a;
            B = b;
            C = c;
            D = d;
            Lit = lit;
            Shade = shade;
            Toward = toward;
            Hard = hard;
            Center = (a + b + c + d) * 0.25f;
            Depth = depth;
            Layer = layer;
            Order = order;
            Soft = soft;
            U0 = u0;
            U1 = u1;
        }

        public Texture2D Texture { get; }
        public SimVec2 A { get; }
        public SimVec2 B { get; }
        public SimVec2 C { get; }
        public SimVec2 D { get; }
        public Color Lit { get; }
        public Color Shade { get; }
        public SimVec2 Toward { get; }
        public bool Hard { get; }
        public SimVec2 Center { get; }
        public float Depth { get; }
        public int Layer { get; }
        public int Order { get; }
        public bool Soft { get; }
        public float U0 { get; }
        public float U1 { get; }
    }
}

using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

// Paint at a fixed pixel grid. The PNGs are checked in so normal builds need no art toolchain.
string output = Path.GetFullPath("src/Mosslight/Assets");
Directory.CreateDirectory(output);
var rng = new Random(23);
Bitmap canvas = new(1, 1);
int Rand(int min, int max) => rng.Next(min, max);
int Mix(int a, int b, double t)
{
    t = Math.Clamp(t, 0, 1);
    int C(int shift) => (int)(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t) << shift;
    return C(16) | C(8) | C(0);
}
void Box(int x, int y, int w, int h, int c)
{
    var color = Color.FromArgb(unchecked((int)0xff000000) | c);
    for (int j = Math.Max(0, y); j < Math.Min(canvas.Height, y + h); j++)
        for (int i = Math.Max(0, x); i < Math.Min(canvas.Width, x + w); i++)
            canvas.SetPixel(i, j, color);
}
void Glow(int x, int y, int radius, int c, double strength)
{
    for (int j = -radius; j <= radius; j++)
        for (int i = -radius; i <= radius; i++)
        {
            if (i + x < 0 || j + y < 0 || i + x >= canvas.Width || j + y >= canvas.Height) continue;
            double f = Math.Max(0, 1 - Math.Sqrt(i * i + j * j) / radius);
            Box(x + i, y + j, 1, 1, Mix(canvas.GetPixel(x + i, y + j).ToArgb(), c, f * f * strength));
        }
}
void Star(int x, int y, int r, int c)
{
    Box(x - r, y, r * 2 + 1, 1, c);
    Box(x, y - r, 1, 2 * r + 1, c);
}
void Save(string name, int k)
{
    using var target = new Bitmap(canvas.Width * k, canvas.Height * k);
    using var g = Graphics.FromImage(target);
    g.InterpolationMode = InterpolationMode.NearestNeighbor;
    g.PixelOffsetMode = PixelOffsetMode.Half;
    g.DrawImage(canvas, 0, 0, target.Width, target.Height);
    target.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
    canvas.Dispose();
}
void Landscape(string name, bool night, bool autumn)
{
    rng = new Random(42);
    canvas = new Bitmap(480, 144);
    int P(int day, int dusk, int amber) => autumn ? amber : night ? dusk : day;
    int zenith = P(0x488ad0, 0x231e50, 0x845599), horizon = P(0xffedbe, 0xec99b5, 0xffcd86),
        sky = P(0x94dbef, 0x5954a1, 0xf39786), lake = P(0x329eae, 0x292e66, 0x994e73);
    for (int y = 0; y < 144; y++) Box(0, y, 480, 1, y < 48 ? Mix(zenith, sky, y / 48d) :
        y < 94 ? Mix(sky, horizon, (y - 48) / 40d) : Mix(horizon, lake, (y - 90) / 47d));
    for (int i = 0; i < 110; i++)
    {
        int x = Rand(0, 480), y = Rand(0, 48);
        if (night || autumn) Star(x, y, i % 9 == 0 ? 1 : 0, Mix(zenith, 0xffffef, Rand(3, 10) / 10d));
    }
    int sun = P(0xfffeda, 0xfff9cd, 0xffedab);
    Glow(280, 54, 93, sun, .55);
    for (int y = -13; y <= 13; y++)
    {
        int width = (int)Math.Sqrt(182 - y * y);
        Box(280 - width, 54 + y, 2 * width + 1, 1, sun);
    }
    for (int i = 0; i < 24; i++)
    {
        int x = Rand(0, 490), y = Rand(10, 71), w = Rand(11, 56);
        int color = Mix(sky, horizon, y / 86d);
        if (!night && !autumn) color = Mix(color, 0xfffefe, .8);
        for (int j = 0; j < 6; j++) Box(x + Rand(0, w), y - Rand(0, 4) * 2, Rand(4, w / 2 + 5), 4, color);
        Box(x - 4, y + 2, w + 10, 1, Mix(color, sun, .6));
    }
    // Three staggered ranges with stepped snow caps, then conifer silhouettes.
    for (int n = 0; n < 4; n++)
    {
        int rock = new[]{P(0x97b1ca,0x8d78ba,0xca7788),P(0x6f96b3,0x655e9c,0xa45b79),
            P(0x4a8697,0x423e7c,0x73456b),P(0x286675,0x292b58,0x423659)}[n];
        double rough = 0;
        for (int x = 0; x < 480; x += 2)
        {
            rough = Math.Clamp(rough + Rand(-1, 2), -4, 4);
            var ridge = Math.Abs((x + 38 * n) % 114 - 57) * .51 + Math.Sin(x * .07 + n) * 5;
            int y = (int)(43 + n * 14 + ridge * (1 - n * .12) + rough + Math.Max(0, 37 - Math.Abs(x - 280)) * .55);
            if (y >= 95) continue;
            Box(x, y, 2, 95 - y, rock);
            if (y < 55 + n * 9) Box(x, y, 2, Rand(2, 7), Mix(rock, horizon, .63));
            if (n >= 2) Box(x, y - Rand(1, 7), 1, 7, rock);
        }
    }
    for (int i = 0; i < 350; i++)
    {
        int x = Rand(0, 480), y = Rand(95, 144);
        Box(x, y, Rand(2, 14), 1, Mix(lake, horizon, Rand(1, 8) / 10d));
        if (i % 5 == 0) Box(280 + Rand(-1, 2) * Rand(0, y - 85), y, Rand(1, 11), 1, sun);
    }
    void Pine(int x, int y, int height, int shade)
    {
        Box(x - 1, y - height, 3, height, shade);
        for (int i = 1; i < height * 4 / 5; i++)
        {
            int b = 1 + i / 7 + i % 9 / 2;
            Box(x - b, y - height + i, b * 2 + 1, 1, shade);
        }
    }
    for (int i = 0; i < 98; i++)
    {
        int x = Rand(0, 480);
        int y = 124 - Math.Abs(x - 260) / 6 + Rand(-4, 5);
        if (x > 210 && x < 330) continue;
        int c = P(0x225065, 0x20234c, 0x382c51);
        Pine(x, y, Rand(8, 44), c);
        Box(x - 8, y, 17, 112 - y, c);
    }
    int shade = P(0x163544, 0x151731, 0x241e39);
    void Ledge(int x, int y, int w)
    {
        Box(x, y, w, 144 - y, shade);
        for (int i = 0; i < w; i += 4)
        {
            Box(x + i, y + 4, 4, Rand(5, 19), Mix(shade, 0x946767, Rand(0, 4) * .1));
            int green = P(0x4fa065, 0x367373, 0xbd7344);
            Box(x + i, y, 4, Rand(3, 10), Mix(shade, green, Rand(4, 11) * .1));
            Box(x + i, y - 1, 4, 2, P(0xb9db69, 0x71bc91, 0xf7ba54));
            if (Rand(0, 3) == 0) Box(x + i + 1, y - Rand(2, 5), 1, 4, green);
        }
    }
    for (int x = 0; x < 246; x += 18) Ledge(x, 92 + x / 5 + Rand(-3, 4), 18);
    Ledge(296, 128, 184); Ledge(313, 122, 167); Ledge(327, 115, 153); Ledge(407, 107, 73);
    // The old gate. Stray vines hang from the lintel.
    void Stone(int x, int y, int w)
    {
        int c = P(0x65818b, 0x535377, 0x785265);
        Box(x, y, w, 8, shade); Box(x + 1, y, w - 5, 7, c);
        Box(x + 1, y, w - 4, 1, Mix(c, sun, .54));
        Box(x + w - 4, y, 4, 7, Mix(c, shade, .64));
        Box(x + Rand(2, w - 5), y + 3, 3, 2, Mix(c, shade, .34));
    }
    for (int i = 0; i < 6; i++) foreach (int x in new[] { 349, 391 }) Stone(x, 106 - i * 8, 13);
    for (int x = 344; x < 408; x += 16) Stone(x, 58, 16);
    Stone(360, 65, 9); Stone(384, 65, 9);
    for (int x = 343; x < 408; x += 3)
    {
        Box(x, 55, 3, Rand(4, 11), P(0x408255, 0x286057, 0x995541));
        Box(x, 54, 3, 2, P(0xb6d868, 0x8bf2ad, 0xffc258));
        if (Rand(0, 5) == 0) Box(x, 55, 1, Rand(11, 26), P(0x428956, 0x3f9186, 0xc37840));
    }
    void Lantern(int x, int y, int h)
    {
        Box(x, y, 1, h, shade); y += h;
        Box(x - 3, y, 7, 10, shade); Box(x - 4, y + 1, 9, 1, shade);
        Box(x - 2, y + 2, 5, 6, 0xff932d); Box(x - 1, y + 3, 3, 4, 0xffffae);
        Glow(x, y + 5, 23, 0xffb534, .7);
    }
    Lantern(376, 66, 8);
    // A blocky flowering tree, with a second lantern and falling petals.
    Box(434, 24, 14, 82, shade); Box(415, 47, 19, 7, shade); Box(413, 30, 7, 24, shade);
    for (int i = 0; i < 32; i++) Box(Rand(434, 446), Rand(40, 100), 2, 7, Mix(shade, 0x8b4754, .43));
    for (int i = 0; i < 62; i++)
    {
        int x = Rand(386, 490), y = Rand(-14, 28) + Math.Abs(x - 443) / 4, w = Rand(8, 28);
        int c = P(0xf995aa, 0xb45b99, 0xf07654);
        Box(x, y, w, 13, Mix(c, shade, .45)); Box(x, y, w, 9, c);
        Box(x, y, w, 3, Mix(c, sun, .46));
        for (int j = 0; j < 6; j++) Box(x + Rand(0, w), y + Rand(1, 12), 2, 2, Mix(c, sun, Rand(0, 6) * .1));
    }
    Lantern(419, 54, 13);
    for (int i = 0; i < 74; i++)
    {
        int x = Rand(302, 480), y = Rand(30, 133);
        Box(x, y, 2, 1, P(0xffacc2, 0xfda5d0, 0xffc470));
    }
    for (int i = 0; i < 32; i++)
    {
        int x = Rand(323, 475), y = Rand(108, 140);
        Box(x, y, 1, 6, 0x497853);
        Star(x, y, 1, i % 3 == 0 ? 0xffbe41 : 0xffe6bc);
    }
    for (int i = 0; i < 12; i++) Pine(Rand(0, 113), 140, Rand(91, 161), shade);
    for (int i = 0; i < 8; i++)
    {
        int x = Rand(215, 266), y = Rand(34, 54);
        Box(x, y, 2, 1, shade); Box(x + 2, y + 1, 1, 1, shade); Box(x + 3, y, 2, 1, shade);
    }
    for (int x = 0; x < 258; x++)
        for (int y = 0; y < 144; y++)
            Box(x, y, 1, 1, Mix(canvas.GetPixel(x, y).ToArgb(), 0x081525, Math.Min(.78, (258 - x) / 210d)));
    Save(name, 4);
}
Landscape("Dawn", false, false);
Landscape("Moonrise", true, false);
Landscape("Honey", true, true);

void Sprite(string name, string[] rows, string palette)
{
    var colors = palette.Split(' ').Select(s => Convert.ToInt32(s, 16)).ToArray();
    canvas = new Bitmap(16, 16);
    for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] != '.') Box(x, y, 1, 1, colors[rows[y][x] - '0']);
    Save(name, 16);
}
Sprite("Sprout", [
".........00000..","..0000..033440..","..04430034400...","...00330300.....",
".....000200.....","...0222222200...","..022112211220..",".02111111111120.",
".02110111101120.",".02110111101120.",".02155100155120.",".02211111111220.",
"..032222222230..","..033333333330..","...0000000000...","................"
], "14313a d7ff9a 8fd96b 48a574 9cee63 f4ac76");
Sprite("Block", [
".......11.......",".....112211.....","...1121122211...",".11222321122211.",
".32111222211223.",".33322111222333.",".54333222233344.",".65443333334454.",
".55456443445564.",".56555543354654.",".66556565565544.",".55655565444644.",
"...5565654554...",".....656654.....",".......64.......","................"
], "000000 c3ed70 92d34a 5ca640 76423b b9744a e49a5b");
Sprite("Chest", [
"................","......0000......","....00111100....","..001112211100..",
".01112222111130.",".02221111113330.",".04222211333340.",".00042233340000.",
".04400050004330.",".01244055043340.",".01222050033340.",".01222203333340.",
".00422203333400.","...0042033400...",".....000000.....","................"
], "36243b ffce68 e89738 ad532e 703737 f6ebca");
Sprite("Crystal", [
".......66.......","......6116......",".....611236.....",".....612336.....",
".66..612336..6..",".616.612336.616.",".61266123366126.",".62236123361236.",
".62236123461236.","..623612346236..","..623462364346..","...6344626346...",
"....64443446....",".....666666.....","................","................"
], "000000 d3fcff 92b1ff 8462ea 563795 2b1750 47265e");
Sprite("Shroom", [
"................",".....00000......","...001112200....","..01166112220...",
"..01166111220...",".0121111266220..",".0211111266220..","022221111112220.",
"033322222223330.","000333333330000.","....0544440.....","....0544440.....",
"...005544450....","..0330000000....","..000...........","................"
], "44263b ff7060 d94246 96364a ffeaca d79468 fff5d0");
var png = File.ReadAllBytes(Path.Combine(output, "Sprout.png"));
using var ico = new BinaryWriter(File.Create(Path.Combine(output, "Mosslight.ico")));
ico.Write(new byte[] { 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 0, 32, 0 });
ico.Write(png.Length); ico.Write(22); ico.Write(png);

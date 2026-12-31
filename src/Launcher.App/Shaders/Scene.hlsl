// Scène Black Orbital : orbite, plongée, horizon.
// Portage du shader GLSL de docs/prototype/Fusion.dc.html. Les constantes viennent de SceneAnimator.
// Différences volontaires avec le GLSL :
//  - pow(x, 2) avec x négatif donne un pixel invalide en HLSL : remplacé par Square(x) ;
//  - smoothstep aux bornes inversées : écrit 1 - smoothstep aux bornes normales, même résultat ;
//  - SV_Position compte depuis le haut, gl_FragCoord depuis le bas : plus d'inversion verticale.
// Ajouts après le prototype : une surface propre à chaque planète, du relief, et la planète survolée qui s'éclaire.

cbuffer Scene : register(b0)
{
    float2 Resolution;   // pixels réels
    float2 Center;       // pixels logiques
    float SceneScale;
    float PixelScale;    // pixels réels par pixel logique
    float Light;
    float Rotation;
    float FieldOfView;
    float Dive;          // 0 : orbite, 1 : horizon
    float FocusX;        // la lumière suit le texte
    float Stretch;       // largeur de l'anneau, 1 pour un cercle
    float4 Eye;
    float4 Forward;
    float4 Up;
    float4 Accent;
    float4 Bodies[8];    // x, y, rayon, distance
    float4 Colors[8];
    float4 Seconds[8];   // seconde couleur, puis survol
    float4 States[8];    // choisie, visibilité, horizon, numéro
};

float4 VertexMain(uint id : SV_VertexID) : SV_Position
{
    // Un seul triangle qui couvre tout l'écran, dans le sens horaire : Direct3D élimine l'autre sens.
    return float4(id == 2 ? 3.0 : -1.0, id == 1 ? 3.0 : -1.0, 0.0, 1.0);
}

float Square(float x) { return x * x; }

float Hash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float ValueNoise(float3 x)
{
    float3 i = floor(x), f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
        f.z);
}

// Chaque échelle est tournée : sans cela, les grilles du bruit s'alignent et dessinent des marches d'escalier.
float Fractal(float3 p)
{
    static const float3x3 Turn = { 0.00, 0.80, 0.60, -0.80, 0.36, -0.48, -0.60, -0.48, 0.64 };
    float3 second = mul(Turn, p) * 2.1, third = mul(Turn, second) * 2.05, fourth = mul(Turn, third) * 2.02;
    return ValueNoise(p) * 0.5 + ValueNoise(second) * 0.27 + ValueNoise(third) * 0.15 + ValueNoise(fourth) * 0.08;
}

// Filaments : 1 sur une ligne de crête, 0 ailleurs.
float Ridge(float3 p)
{
    float a = 1.0 - abs(ValueNoise(p) * 2.0 - 1.0), b = 1.0 - abs(ValueNoise(p * 2.3 + 5.1) * 2.0 - 1.0);
    return a * a * 0.65 + b * b * 0.35;
}

// Forme du terrain d'une planète, de 0 à 1, puis un détail pour colorer. Le numéro choisit le genre : la couleur ne suffit pas à
// reconnaître une commande. Tous les genres partagent les mêmes bruits : un shader court se crée plus vite à l'ouverture.
float2 Terrain(float3 q, float seed, float3 salt, float closeness)
{
    // 0 METACRAFT, courants. 1 Valorant, lave. 2 Mode dev, continents. 3 Compiler, braise.
    // 4 Presse-papiers, tempêtes. 5 Libérer de l'espace, bandes gazeuses. 6 Mode focus, glace.
    static const float WarpScale[8] = { 2.4, 3.0, 1.9, 5.0, 1.6, 2.2, 3.0, 1.0 };
    int kind = (int)(seed + 0.5);
    float warp = Fractal(q * WarpScale[kind] + (kind == 3 ? 0.0 : salt));
    // Grain fin, pour la grande planète seulement : ailleurs il serait plus petit qu'un pixel.
    float grain = 0.0;
    [branch] if (closeness > 0.0)
    {
        float3 fine = float3(dot(q, float3(0.36, 0.48, -0.80)), dot(q, float3(-0.80, 0.60, 0.00)), dot(q, float3(0.48, 0.64, 0.60)));
        grain = (ValueNoise(fine * 27.0) - 0.5) + (ValueNoise(fine.zxy * 61.0) - 0.5) * 0.55;
        // Sur des courants, trop de grain ferait de la roche.
        grain *= closeness * (kind == 0 || kind == 4 ? 0.35 : kind == 2 ? 0.6 : 1.0);
        warp += grain * 0.055;
    }

    float3 spot = q * 6.0 + salt;
    if (kind == 0) spot = float3(q.x * 1.1, q.y * 5.2 + warp * 2.6, q.z * 1.1) + 1.7 * salt;
    if (kind == 2) spot = float3(q.x * 1.6, q.y * 4.2, q.z * 1.6) + 3.1;
    if (kind == 4) spot = q * 3.2 + warp * 2.45;
    if (kind == 5) spot = float3(q.x * 2.2, q.y * 7.0, q.z * 2.2) + salt;
    float detail = Fractal(spot) + grain * 0.10;

    float cracks = 0.0;
    [branch] if (kind == 1 || kind == 3 || kind == 6)
    {
        float3 bent = kind == 3 ? q : q + (kind == 1 ? 0.26 : 0.12) * warp;
        float size = kind == 1 ? 2.1 : kind == 3 ? 3.4 : 1.9;
        [loop]
        for (int k = 0; k < 2; k++)
        {
            float ridge = Ridge(bent * size + salt + (kind == 3 ? 0.35 * warp : 0.0));
            cracks = max(cracks, kind == 3 ? 1.0 - ridge : smoothstep(0.58 + 0.06 * k, 1.0, ridge) * (1.0 - 0.42 * k));
            if (kind == 3) break;
            size *= 2.45;
        }
    }

    float height = smoothstep(0.28, 0.70, detail);
    if (kind == 1) height = cracks;
    if (kind == 2) height = smoothstep(0.46, 0.56, warp) * (0.55 + 0.45 * smoothstep(0.52, 0.80, warp + grain * 0.12));
    if (kind == 3) height = smoothstep(0.22, 0.95, cracks);
    if (kind == 4) height = 0.5 + 0.5 * sin(warp * 15.4 + q.y * 3.0 + detail * 4.0);
    if (kind == 5)
    {
        float flow = q.y * 9.0 + (detail - 0.5) * 3.4;
        height = 0.5 + 0.32 * sin(flow) + 0.18 * sin(flow * 2.7 + 1.3);
    }
    if (kind == 6) height = saturate(1.05 - cracks * 0.9 - 0.42 * warp);
    return float2(height, detail);
}

float3 OnPlanet(float3 normal, float turn)
{
    float c = cos(turn), s = sin(turn);
    return float3(normal.x * c - normal.z * s, normal.y * 0.94 + normal.x * 0.3, normal.x * s + normal.z * c);
}

float4 PixelMain(float4 position : SV_Position) : SV_Target
{
    float2 p = position.xy / PixelScale;
    float width = Resolution.x / PixelScale;
    float2 uv = (p - Center) / SceneScale;
    uv.y = -uv.y;
    float3 ray = normalize(float3(uv.x, 0.0, 0.0) + uv.y * Up.xyz + FieldOfView * Forward.xyz);
    float3 color = 0.0;

    // Anneau de l'orbite.
    float travel = ray.y < 0.0 ? -Eye.y / ray.y : -1.0;
    float ringDepth = 1e5, ringAmount = 0.0;
    float3 ringColor = lerp(Accent.rgb, 1.0, 0.25);
    if (travel > 0.0)
    {
        float3 ground = Eye.xyz + ray * travel;
        float gap = abs(length(ground.xz / float2(Stretch, 1.0)) - 3.0);
        float lineWidth = travel * 2.2 / (SceneScale * FieldOfView * PixelScale);
        ringAmount = ((1.0 - smoothstep(0.0, lineWidth * 1.6, gap)) * 0.75 + exp(-gap / 0.10) * 0.16)
            * lerp(0.18, 1.0, smoothstep(-3.6, 3.2, ground.z)) * (1.0 - smoothstep(0.0, 0.45, Dive));
        ringDepth = travel * dot(ray, Forward.xyz);
    }

    bool ringDone = false;
    float covered = 0.0;
    float3 sun = normalize(float3(-0.62, 0.72, 0.60));
    float x = p.x - FocusX;
    float wide = exp(-Square(x / (width * 0.36)));
    float narrow = exp(-Square(x / (width * 0.07 + 34.0)));

    [loop]
    for (int i = 0; i < 8; i++)
    {
        float radius = Bodies[i].z;
        if (radius < 0.5) continue;
        // Une planète cache l'anneau qui la traverse sur tout son disque. Sur les côtés, il vient droit vers l'œil : d'où cette marge.
        float front = Bodies[i].w - (States[i].y < 0.0 ? 0.0 : 1.5);
        if (!ringDone && front < ringDepth)
        {
            color = lerp(color, ringColor, ringAmount);
            ringDone = true;
        }

        float3 main = Colors[i].rgb, second = Seconds[i].rgb;
        float hot = States[i].x, dim = States[i].y, glow = States[i].z, seed = States[i].w, hover = Seconds[i].a;
        float2 offset = p - Bodies[i].xy;
        float edge = length(offset) - radius;
        float away = max(edge, 0.0);
        float outside = smoothstep(-0.6, 0.6, edge);

        // Halo autour de la planète, puis lueur de l'horizon.
        if (edge > -0.6 && dim > 0.0)
        {
            color += main * exp(-away / (radius * (0.17 + 0.10 * hot))) * (0.12 + 0.42 * hot + 0.26 * hover * (1.0 - hot)) * dim * (1.0 - glow) * outside;
            if (glow > 0.001)
            {
                float3 halo = second * exp(-away / 88.0) * 0.62 * wide
                    + main * exp(-away / 26.0) * 0.85 * wide
                    + lerp(main, 1.0, 0.75) * exp(-away / 6.0) * 0.75 * narrow;
                color += halo * glow * outside * (1.0 - 0.9 * covered);
            }
        }

        // Surface.
        float alpha = saturate(-edge * PixelScale + 0.5);
        [branch] if (alpha > 0.0)
        {
            float3 surface = 0.0;
            [branch] if (glow < 0.999)
            {
                float2 xy = float2(offset.x, -offset.y) / radius;
                float3 normal = float3(xy, sqrt(max(1.0 - dot(xy, xy), 0.0)));
                float facing = dot(normal, sun);
                float lit = smoothstep(-0.22, 0.95, facing);
                float rim = pow(saturate(1.0 - normal.z), 3.2);
                [branch] if (dim < 0.0)
                {
                    surface = Accent.rgb * rim * (0.35 + 1.1 * smoothstep(-0.4, 0.9, facing)) * (1.0 - smoothstep(0.0, 0.5, Dive));
                }
                else
                {
                    float turn = Rotation * 0.8 + seed * 1.7;
                    float3 salt = 7.3 * second;
                    // Relief : une pente qui monte vers le soleil s'éclaire, l'autre versant s'assombrit. Invisible sur une petite planète.
                    float band = 0.0, detail = 0.0, relief = 1.0;
                    int samples = radius > 64.0 ? 2 : 1;
                    float closeness = smoothstep(64.0, 120.0, radius);
                    [loop]
                    for (int k = 0; k < samples; k++)
                    {
                        float2 terrain = Terrain(OnPlanet(k == 0 ? normal : normalize(normal + sun * 0.035), turn), seed, salt, closeness);
                        if (k == 0) { band = terrain.x; detail = terrain.y; }
                        else relief = clamp(1.0 + (band - terrain.x) * 1.5 * closeness, seed == 2.0 ? 0.68 : 0.45, 1.6);
                    }

                    // Fond, sommets, lueur propre et brillance de chaque genre.
                    int kind = (int)(seed + 0.5);
                    float3 low = second * 0.8, high = main;
                    float white = smoothstep(0.78, 1.0, band) * 0.35, ember = 0.0, gloss = 0.32;
                    if (kind == 1) { low = second * (0.16 + 0.62 * detail); white = 0.0; ember = band * 0.55; gloss = 0.14; }
                    if (kind == 2) { low = second * 0.75; white = smoothstep(0.52, 0.74, detail) * 0.62; gloss = 0.55 * (1.0 - band); }
                    // Villes allumées sur les terres, côté nuit. Trop petites pour se voir sur une planète lointaine.
                    [branch] if (kind == 2 && radius > 64.0)
                    {
                        float3 street = OnPlanet(normal, turn);
                        float town = smoothstep(0.42, 0.80, ValueNoise(street * 7.0 + 2.6));
                        ember = (smoothstep(0.62, 0.95, ValueNoise(street * 74.0)) * 2.6 * town + 0.10 * town * town) * smoothstep(0.15, 0.55, band)
                            * (1.0 - smoothstep(0.0, 0.30, lit)) * closeness;
                    }
                    if (kind == 3) { low = second * 0.55; high = lerp(main, float3(1.0, 0.86, 0.55), band * band * 0.55); white = 0.0; ember = band * 0.22; gloss = 0.08; }
                    if (kind == 4) { low = lerp(second, main, 0.25) * 0.6; white = smoothstep(0.86, 1.0, band) * 0.3; }
                    if (kind == 6) { low = second * 0.9; high = lerp(main, 1.0, 0.45); white = 0.0; gloss = 0.7; }
                    float3 ground = lerp(lerp(low, high, band), 1.0, white);
                    float shine = pow(max(dot(reflect(float3(0.0, 0.0, -1.0), normal), sun), 0.0), 26.0);
                    // Fine couche d'air du côté éclairé, et lueur du soir là où le jour s'arrête.
                    float air = pow(saturate(1.0 - normal.z), 3.6) * smoothstep(-0.45, 0.50, facing);
                    float dusk = lit * (1.0 - lit) * (1.0 - smoothstep(0.0, 0.45, facing));
                    surface = (ground * lit * relief * 1.25 + main * ember * (1.0 - lit) + main * rim * (0.25 + 0.9 * lit + 0.5 * hover)
                        + shine * gloss + lerp(main, 1.0, 0.60) * air * 1.1 + second * dusk * 1.6) * dim * (1.0 + 0.18 * hover * (1.0 - hot));
                }
            }
            if (glow > 0.001)
            {
                float depth = max(-edge, 0.0);
                float3 inner = main * exp(-depth / 9.0) * 0.24 * wide;
                if (depth < 130.0)
                {
                    float veil = smoothstep(0.36, 0.72, Fractal(float3(x * 0.012 + seed * 9.0, sqrt(depth) * 0.62, seed * 3.0 + Rotation * 0.5)));
                    inner += lerp(second, main, veil) * veil * exp(-depth / 30.0) * 0.62 * wide;
                }
                surface = lerp(surface, inner, glow);
            }
            color = lerp(color, surface, alpha);
            if (dim > 0.0) covered = lerp(max(covered, alpha * (1.0 - glow)), 0.0, alpha * glow);
        }

        // Trait lumineux de l'horizon.
        if (glow > 0.001)
            color += lerp(main, 1.0, narrow * 0.95) * exp(-abs(edge) / 1.2) * (0.14 + 0.55 * wide + 0.9 * narrow) * glow;
    }
    if (!ringDone) color = lerp(color, ringColor, ringAmount);

    // Le seuil ramène les halos à zéro : le fond reste #000000 exact, et le grain ne touche jamais le noir.
    color = max(color * Light - 0.012, 0.0);
    color += (Hash(float3(position.xy, 1.0)) - 0.5) / 170.0 * step(0.004, max(color.r, max(color.g, color.b)));
    return float4(saturate(color), 1.0);
}

#version 330 core
// One directional light + ambient, with optional quantisation into hard brightness bands,
// an optional distance fade toward a colour (stepped into bands like the lighting), and up to
// MaxPointLights point lights (shots, explosions, glowing parts) for dark levels.

flat in vec3 vNormal;
flat in vec4 vColour;
in float vDistance;
in vec3 vWorld;

uniform vec3 uLightDirection;   // direction the light travels (normalised)
uniform float uAmbient;         // 0..1
uniform float uBrightness;      // scales the sun and ambient (1 = day, low = night)
uniform float uLightLevels;     // 0 = smooth, otherwise number of bands
uniform bool uFadeOn;
uniform vec3 uFadeColour;
uniform vec2 uFadeRange;        // start, end distance

const int MaxPointLights = 24;
uniform int uPointCount;
uniform vec4 uPointPosition[MaxPointLights];   // xyz world position, w radius
uniform vec3 uPointColour[MaxPointLights];

out vec4 FragColour;

const float FadeBands = 5.0;

void main()
{
    vec3 normal = normalize(vNormal);
    float diffuse = max(dot(normal, -uLightDirection), 0.0);
    float light = (uAmbient + (1.0 - uAmbient) * diffuse) * uBrightness;

    // Point lights: a soft falloff, half wrapped round so faces turned slightly away still catch some.
    vec3 glow = vec3(0.0);
    for (int i = 0; i < uPointCount; i++)
    {
        vec3 toLight = uPointPosition[i].xyz - vWorld;
        float distance = length(toLight);
        float reach = 1.0 - clamp(distance / uPointPosition[i].w, 0.0, 1.0);
        float facing = 0.4 + 0.6 * max(dot(normal, toLight / max(distance, 0.001)), 0.0);
        glow += uPointColour[i] * (reach * reach * facing);
    }

    if (uLightLevels > 0.5)
    {
        light = floor(light * uLightLevels + 0.5) / uLightLevels;
        light = max(light, uAmbient * uBrightness);
        glow = floor(glow * uLightLevels + 0.5) / uLightLevels;
    }

    // Alpha is the lit factor: 0 = full-bright glow, 1 = fully shaded.
    vec3 lit = vec3(light) + glow;
    vec3 colour = vColour.rgb * mix(vec3(1.0), lit, vColour.a);

    if (uFadeOn)
    {
        float fade = clamp((vDistance - uFadeRange.x) / max(uFadeRange.y - uFadeRange.x, 0.001), 0.0, 1.0);
        fade = ceil(fade * FadeBands) / FadeBands;
        colour = mix(colour, uFadeColour, fade);
    }

    FragColour = vec4(colour, 1.0);
}

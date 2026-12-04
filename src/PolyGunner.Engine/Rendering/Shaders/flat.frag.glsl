#version 330 core
// One directional light + ambient, with optional quantisation into hard brightness bands,
// and an optional distance fade toward a colour, stepped into bands like the lighting.

flat in vec3 vNormal;
flat in vec4 vColour;
in float vDistance;

uniform vec3 uLightDirection;   // direction the light travels (normalised)
uniform float uAmbient;         // 0..1
uniform float uLightLevels;     // 0 = smooth, otherwise number of bands
uniform bool uFadeOn;
uniform vec3 uFadeColour;
uniform vec2 uFadeRange;        // start, end distance

out vec4 FragColour;

const float FadeBands = 5.0;

void main()
{
    float diffuse = max(dot(normalize(vNormal), -uLightDirection), 0.0);
    float light = uAmbient + (1.0 - uAmbient) * diffuse;

    if (uLightLevels > 0.5)
    {
        light = floor(light * uLightLevels + 0.5) / uLightLevels;
        light = max(light, uAmbient);
    }

    // Alpha is the lit factor: 0 = full-bright glow, 1 = fully shaded.
    light = mix(1.0, light, vColour.a);
    vec3 colour = vColour.rgb * light;

    if (uFadeOn)
    {
        float fade = clamp((vDistance - uFadeRange.x) / max(uFadeRange.y - uFadeRange.x, 0.001), 0.0, 1.0);
        fade = ceil(fade * FadeBands) / FadeBands;
        colour = mix(colour, uFadeColour, fade);
    }

    FragColour = vec4(colour, 1.0);
}

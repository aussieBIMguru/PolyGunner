#version 330 core
// Nearest-neighbour upscale of the low-res scene with optional 15-bit (5:5:5) colour quantisation.

in vec2 vUv;

uniform sampler2D uScene;
uniform bool uQuantise;

out vec4 FragColour;

void main()
{
    vec3 colour = texture(uScene, vUv).rgb;

    if (uQuantise)
    {
        colour = floor(colour * 31.0 + 0.5) / 31.0;
    }

    FragColour = vec4(colour, 1.0);
}

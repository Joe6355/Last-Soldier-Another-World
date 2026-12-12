Shader "LastSoldier/WinterGround"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex GroundVert
            #pragma fragment WinterFragment
            #include "UnitySprites.cginc"
            v2f GroundVert(appdata_t input)
            {
                v2f output;
                UNITY_INITIALIZE_OUTPUT(v2f, output);
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.texcoord = input.texcoord;
                output.color = input.color * _Color;
                return output;
            }
            fixed4 WinterFragment(v2f input) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(input.texcoord);
                // Keep the tile texture's original silhouettes, stippling and outlines.
                if (c.g > c.r * 1.2 && c.g > c.b * 1.04)
                    c.rgb = lerp(fixed3(.29,.48,.56),fixed3(.94,.99,.97),saturate(c.g * 1.38 - .18));
                else if (c.b > c.r * 1.35 && c.b > c.g && c.g > .28)
                    c.rgb = lerp(fixed3(.12,.42,.65),fixed3(.69,.90,.98),c.g * c.g);
                c *= input.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}

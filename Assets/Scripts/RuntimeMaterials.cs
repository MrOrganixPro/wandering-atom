using UnityEngine;

/// <summary>
/// Materials the game builds at runtime and shares. Lines and trails (the ability aim, zaps,
/// decay waves, the alkali throw, the title atom's electrons) all draw with one plain
/// "Sprites/Default" material, nothing ever changes it, so one is enough.
/// </summary>
public static class RuntimeMaterials
{
    static Material spritesDefault;

    /// <summary>A plain Sprites/Default material (rebuilt if Unity unloaded it after a Play session).</summary>
    public static Material SpritesDefault =>
        spritesDefault != null ? spritesDefault : (spritesDefault = new Material(Shader.Find("Sprites/Default")));
}

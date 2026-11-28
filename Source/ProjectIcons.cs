using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace ResearchOrganized
{
    /// <summary>A research card's icon, picked as Semi Random Research picks its cards' icons: Node Research's era icon for
    /// an emergence project, else the icon of the first thing the project unlocks, else none. Lifetime: session (defs don't change after load).</summary>
    public static class ProjectIcons
    {
        private sealed class Entry
        {
            public Texture2D texture;
            public Def def;
        }

        private static readonly Dictionary<ResearchProjectDef, Entry> cache = new Dictionary<ResearchProjectDef, Entry>();
        private static readonly Dictionary<Def, Texture2D> fallbackIcons = new Dictionary<Def, Texture2D>();

        private static readonly string[] TextureMembers = { "Icon", "uiIcon", "icon", "IconTex" };
        private static readonly string[] PathMembers = { "iconPath", "uiIconPath", "texPath" };

        public static void Draw(Rect rect, ResearchProjectDef project)
        {
            Entry entry = Get(project);
            try
            {
                if (entry.texture != null) GUI.DrawTexture(rect, entry.texture, ScaleMode.ScaleToFit);
                else if (entry.def != null) Widgets.DefIcon(rect, entry.def);
            }
            catch (Exception)
            {
                entry.texture = null;
                entry.def = null;
            }
        }

        private static Entry Get(ResearchProjectDef project)
        {
            if (cache.TryGetValue(project, out Entry entry)) return entry;
            entry = new Entry();
            try
            {
                entry.texture = EmergenceIcon(project);
                if (entry.texture == null)
                {
                    foreach (Def unlocked in project.UnlockedDefs)
                    {
                        if (unlocked == null) continue;
                        if (VanillaDraws(unlocked)) { entry.def = unlocked; break; }
                        Texture2D icon = Fallback(unlocked);
                        if (icon != null) { entry.texture = icon; break; }
                    }
                }
            }
            catch (Exception)
            {
            }
            cache[project] = entry;
            return entry;
        }

        /// <summary>Node Research's era icon for the era an emergence project leads to; null for other projects.</summary>
        private static Texture2D EmergenceIcon(ResearchProjectDef project)
        {
            if (project.modExtensions == null) return null;
            foreach (DefModExtension extension in project.modExtensions)
            {
                if (extension == null || extension.GetType().Name != "EmergenceExtension") continue;
                if (extension.GetType().GetField("targetLevel")?.GetValue(extension) is TechLevel target)
                    return ContentFinder<Texture2D>.Get("NodeResearch/TechLevels/" + target, false)
                        ?? ContentFinder<Texture2D>.Get("UI/TechLevels/" + target, false);
                return null;
            }
            return null;
        }

        // The defs Widgets.DefIcon gives an icon.
        private static bool VanillaDraws(Def def)
        {
            if (def is RecipeDef recipe) return recipe.UIIconThing != null || recipe.UIIcon != null;
            if (def is TerrainDef terrain) return terrain.uiIcon != null;
            return def is ThingDef || def is PawnKindDef || def is FactionDef || def is StyleItemDef || def is BodyTypeDef
                || def is HeadTypeDef || def is GeneDef || def is XenotypeDef || def is PsychicRitualDef;
        }

        private static Texture2D Fallback(Def def)
        {
            if (fallbackIcons.TryGetValue(def, out Texture2D cached)) return cached;
            Texture2D icon = null;
            if (def is RecipeDef recipe) icon = RecipeIcon(recipe);
            if (icon == null) icon = FindTexture(def);
            fallbackIcons[def] = icon;
            return icon;
        }

        // A surgery or recipe without its own icon: what it makes, else the part it installs.
        private static Texture2D RecipeIcon(RecipeDef recipe)
        {
            if (!recipe.products.NullOrEmpty() && recipe.products[0].thingDef != null) return recipe.products[0].thingDef.uiIcon;
            return recipe.addsHediff?.spawnThingOnRemoved?.uiIcon;
        }

        // Icons on defs Widgets.DefIcon leaves blank (memes, precepts, styles and similar), found by member name.
        private static Texture2D FindTexture(Def def)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type type = def.GetType();
            foreach (string member in TextureMembers)
            {
                PropertyInfo property = type.GetProperty(member, flags);
                if (property != null && typeof(Texture).IsAssignableFrom(property.PropertyType) && property.GetIndexParameters().Length == 0
                    && property.GetValue(def, null) is Texture2D fromProperty && fromProperty != BaseContent.BadTex)
                    return fromProperty;
                FieldInfo field = type.GetField(member, flags);
                if (field != null && field.GetValue(def) is Texture2D fromField && fromField != BaseContent.BadTex) return fromField;
            }
            foreach (string member in PathMembers)
            {
                FieldInfo field = type.GetField(member, flags);
                if (field != null && field.GetValue(def) is string path && !path.NullOrEmpty())
                {
                    Texture2D texture = ContentFinder<Texture2D>.Get(path, false);
                    if (texture != null) return texture;
                }
            }
            return null;
        }
    }
}

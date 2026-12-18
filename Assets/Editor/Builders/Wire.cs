using System;
using UnityEditor;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>Rellena campos [SerializeField] privados desde los builders, como haría el Inspector.</summary>
    public static class Wire
    {
        public static void Set(UnityEngine.Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field) ?? throw new ArgumentException($"{target.GetType().Name} no tiene el campo '{field}'");
                Assign(p, value, target, field);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assign(SerializedProperty p, object value, UnityEngine.Object target, string field)
        {
            switch (value)
            {
                case UnityEngine.Object o: p.objectReferenceValue = o; break;
                case null: p.objectReferenceValue = null; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Color c: p.colorValue = c; break;
                case Vector3 v: p.vector3Value = v; break;
                case Array arr when p.isArray:
                    p.arraySize = arr.Length;
                    for (int i = 0; i < arr.Length; i++) Assign(p.GetArrayElementAtIndex(i), arr.GetValue(i), target, field);
                    break;
                case Vector2 v2: p.vector2Value = v2; break;
                case Enum e: p.intValue = Convert.ToInt32(e); break;
                case double d: p.doubleValue = d; break;
                case object o when p.propertyType == SerializedPropertyType.Generic && !o.GetType().IsPrimitive:
                    // Clase [Serializable] anidada: copia sus campos públicos y [SerializeField] uno a uno.
                    foreach (var fi in o.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    {
                        if (!fi.IsPublic && fi.GetCustomAttributes(typeof(UnityEngine.SerializeField), false).Length == 0) continue;
                        var child = p.FindPropertyRelative(fi.Name);
                        if (child != null) Assign(child, fi.GetValue(o), target, field + "." + fi.Name);
                    }
                    break;
                default: throw new ArgumentException($"Tipo no soportado para {target.GetType().Name}.{field}: {value.GetType().Name}");
            }
        }
    }
}

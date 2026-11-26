using UnityEditor;
using UnityEngine;
using PriorityVolumes;

// Keep the serialized component reference, but let authors select prefab assets.
[CustomPropertyDrawer(typeof(BlockPrefabAttribute))]
public sealed class BlockPrefabDrawer : PropertyDrawer
{
    public static bool TryResolve(GameObject asset, out BlockAuthoring block, out string error)
    {
        block = null;
        error = null;
        if (!asset)
            return true;
        if (!EditorUtility.IsPersistent(asset) || !PrefabUtility.IsPartOfPrefabAsset(asset))
        {
            error = "Project 창의 Prefab Asset을 선택하세요. Scene 오브젝트는 등록할 수 없습니다.";
            return false;
        }
        var blocks = asset.GetComponentsInChildren<BlockAuthoring>(true);
        if (blocks.Length != 1)
        {
            error = "Prefab 안에 BlockAuthoring이 정확히 하나 있어야 합니다. 현재: " + blocks.Length;
            return false;
        }
        block = blocks[0];
        return true;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var previousMixed = EditorGUI.showMixedValue;
        EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
        try
        {
            var block = property.objectReferenceValue as BlockAuthoring;
            var asset = block ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(block)) : null;
            EditorGUI.BeginChangeCheck();
            var selected = EditorGUI.ObjectField(position, label, asset, typeof(GameObject), false) as GameObject;
            if (EditorGUI.EndChangeCheck())
            {
                if (TryResolve(selected, out var resolved, out var error))
                    property.objectReferenceValue = resolved;
                else
                    Debug.LogWarning(error);
            }
        }
        finally
        {
            EditorGUI.showMixedValue = previousMixed;
            EditorGUI.EndProperty();
        }
    }
}

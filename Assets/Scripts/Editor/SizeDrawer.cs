using APC.Data;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>`[Size("이름")]` — 한국어 이름 · 툴팁이 붙은 배율 슬라이더.</summary>
    [CustomPropertyDrawer(typeof(SizeAttribute))]
    public sealed class SizeDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var size = (SizeAttribute)attribute;
            EditorGUI.Slider(position, property, size.Min, SizeAttribute.Max, new GUIContent(size.Label, label.tooltip));
        }
    }

    /// <summary>`CenterSizeConfig` 인스펙터: 쓰는 법 안내 · 한 번에 되돌리기.</summary>
    [CustomEditor(typeof(CenterSizeConfig))]
    public sealed class CenterSizeConfigEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("1 = 원래 크기, 0.5 = 절반, 5 = 다섯 배(최대)입니다. 이름에 마우스를 올리면 설명이 나옵니다.\n\n"
                + "· 게임을 실행한 채로 움직이면 바로 보이고, 바꾼 값은 실행을 멈춰도 남습니다.\n"
                + "· 새 물류센터(NewGame)의 겉모습만 바뀝니다. 부딪히는 크기, 일하는 자리, 차지하는 땅은 그대로입니다.\n"
                + "· 그래서 많이 키우면 알바가 건물을 뚫고 지나가고, 많이 줄이면 빈 곳에 부딪힙니다. 0.8 ~ 1.2 사이를 권합니다.", MessageType.Info);
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            if (!GUILayout.Button("모두 원래 크기(1)로 되돌리기")) return;
            var each = serializedObject.GetIterator();
            for (var into = true; each.NextVisible(into); into = false)
                if (each.propertyType == SerializedPropertyType.Float) each.floatValue = 1f;
            serializedObject.ApplyModifiedProperties();
        }
    }
}

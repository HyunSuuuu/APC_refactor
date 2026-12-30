using APC.Data;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>`CurvedWorldConfig` 인스펙터: 한국어 이름 · 안내.</summary>
    [CustomEditor(typeof(CurvedWorldConfig))]
    public sealed class CurvedWorldConfigEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("땅이 둥글게 휘어 보이는 효과를 시험합니다. 새 물류센터(NewGame)에서만 보입니다.\n\n"
                + "· 게임을 실행한 채로 움직이면 바로 보이고, 바꾼 값은 실행을 멈춰도 남습니다.\n"
                + "· 그림만 휩니다. 터치, 말풍선, 글자는 아직 맞추지 않아 화면 가장자리로 갈수록 어긋납니다.\n"
                + "· 오브젝트 배치 화면에서는 자동으로 평평해집니다.", MessageType.Info);
            serializedObject.Update();
            Field("on", "켜기");
            Field("shape", "모양");
            Field("strength", "세기");
            Field("fitZoom", "확대에 맞추기");
            Field("sky", "하늘색");
            EditorGUILayout.Space();
            Field("ownCamera", "동물의 숲 카메라");
            using (new EditorGUI.DisabledScope(!serializedObject.FindProperty("ownCamera").boolValue))
            {
                Field("pitch", "내려다보는 각도");
                Field("fieldOfView", "원근감 (시야각)");
                Field("yaw", "보는 방향");
            }
            serializedObject.ApplyModifiedProperties();
        }

        void Field(string name, string label)
        {
            var property = serializedObject.FindProperty(name);
            EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
        }
    }
}

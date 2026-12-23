using System;
using UnityEngine;

namespace CandleFlame.Interactions
{
    /// <summary>手里实际拿着的模型种类（不是物品栏那一格的种类：火柴盒选中时显示的是火柴梗）。</summary>
    public enum HandGripKind { None, Candle, Bottle, Knife, Paper, Matchstick, Matchbox, Candy }

    /// <summary>
    /// 一套握持姿势。palmDelta 是相对默认掌心位置的增量，euler 是相对默认手心朝上的额外旋转。
    /// 每根手指有 4 节骨，四个 Joints 分量（x/y/z/w）分别对应第 1~4 节骨的弯曲角度。
    /// </summary>
    [Serializable]
    public struct HandGripPreset
    {
        [Tooltip("掌心相对默认位置的偏移（grip 本地单位，约等于米）")]
        public Vector3 palmDelta;
        [Tooltip("整只手的额外旋转（度）：x=俯仰，y=左右，z=侧倾")]
        public Vector3 euler;
        [Tooltip("拇指：x=第1节 y=第2节 z=第3节 w=第4节，正数往掌心弯")]
        public Vector4 thumbJoints;
        [Tooltip("食指：x=第1节 y=第2节 z=第3节 w=第4节，正数往掌心弯")]
        public Vector4 indexJoints;
        [Tooltip("中指：x=第1节 y=第2节 z=第3节 w=第4节，正数往掌心弯")]
        public Vector4 middleJoints;
        [Tooltip("无名指：x=第1节 y=第2节 z=第3节 w=第4节，正数往掌心弯")]
        public Vector4 ringJoints;
        [Tooltip("小指：x=第1节 y=第2节 z=第3节 w=第4节，正数往掌心弯")]
        public Vector4 pinkyJoints;

        public float Joint(int finger, int joint)
        {
            Vector4 v;
            switch (finger)
            {
                case 0: v = thumbJoints; break;
                case 1: v = indexJoints; break;
                case 2: v = middleJoints; break;
                case 3: v = ringJoints; break;
                case 4: v = pinkyJoints; break;
                default: return 0f;
            }
            switch (joint)
            {
                case 0: return v.x;
                case 1: return v.y;
                case 2: return v.z;
                case 3: return v.w;
                default: return 0f;
            }
        }
    }
}

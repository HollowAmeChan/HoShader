namespace HoUrpExtension.ObjectBuffer
{
    /// <summary>
    /// 名字 hash（FNV-1a 32）。用途仅限于工具对账、AOV manifest 与 debug 显示——
    /// Hash 用于核对名称。像素中只保存整数 ID。
    /// </summary>
    internal static class HoObjectBufferHash
    {
        private const uint OffsetBasis = 2166136261u;
        private const uint Prime = 16777619u;

        public static uint Compute(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return 0u;
            }

            uint hash = OffsetBasis;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                hash ^= (byte)(c & 0xFF);
                hash *= Prime;
                hash ^= (byte)(c >> 8);
                hash *= Prime;
            }

            return hash;
        }

        /// <summary>部件行的稳定名字：组 ID + 部件名，避免两个角色用同名部件时 hash 相同。</summary>
        public static uint ComputePart(int groupId, string partName)
        {
            return Compute(groupId.ToString() + "/" + (partName ?? string.Empty));
        }
    }
}

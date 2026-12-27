namespace UndeadSurvivor.Economy
{
    /// <summary>购买/领取失败的原因分类（用于 UI 提示与测试断言，不用字符串比较）。</summary>
    public enum PurchaseFailureReason
    {
        /// <summary>没有失败。</summary>
        None,

        /// <summary>金币不足。</summary>
        InsufficientFunds,

        /// <summary>已拥有该商品（如已购买同一把武器）。</summary>
        AlreadyOwned,

        /// <summary>不满足购买条件（如增幅已满层、弹药已满、依赖缺失）。</summary>
        RequirementsNotMet,

        /// <summary>商品数据无效。</summary>
        InvalidItem
    }

    /// <summary>
    /// 同步业务操作的结果对象（购买、兑换增幅等）。
    /// 为什么不靠事件返回结果：购买必须同步知道成功/失败与原因，事件只用于广播「已发生」。
    /// </summary>
    public readonly struct PurchaseResult
    {
        private PurchaseResult(bool success, PurchaseFailureReason reason, string message)
        {
            Success = success;
            FailureReason = reason;
            Message = message;
        }

        /// <summary>操作是否成功。</summary>
        public bool Success { get; }

        /// <summary>失败原因（成功时为 None）。</summary>
        public PurchaseFailureReason FailureReason { get; }

        /// <summary>可直接展示给玩家的提示文本。</summary>
        public string Message { get; }

        /// <summary>构造成功结果。</summary>
        public static PurchaseResult Ok(string message = null)
        {
            return new PurchaseResult(true, PurchaseFailureReason.None, message ?? "操作成功");
        }

        /// <summary>构造失败结果；未提供文本时按原因生成默认提示。</summary>
        public static PurchaseResult Fail(PurchaseFailureReason reason, string message = null)
        {
            return new PurchaseResult(false, reason, message ?? GetDefaultMessage(reason));
        }

        /// <summary>失败原因的默认中文提示。</summary>
        public static string GetDefaultMessage(PurchaseFailureReason reason)
        {
            switch (reason)
            {
                case PurchaseFailureReason.InsufficientFunds:
                    return "金币不足";
                case PurchaseFailureReason.AlreadyOwned:
                    return "已拥有该商品";
                case PurchaseFailureReason.RequirementsNotMet:
                    return "不满足购买条件";
                case PurchaseFailureReason.InvalidItem:
                    return "商品无效";
                default:
                    return "操作失败";
            }
        }
    }
}

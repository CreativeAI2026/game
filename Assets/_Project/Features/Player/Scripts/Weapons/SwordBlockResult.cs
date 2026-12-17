namespace CreativeAI.Gameplay
{
    /// <summary>剣の防御で敵の弾を受けた結果。</summary>
    public enum SwordBlockResult
    {
        /// <summary>防げなかった（防御していない）。</summary>
        None,

        /// <summary>ガードで受けた（パリィの受付外、または連打）。</summary>
        Guarded,

        /// <summary>パリィで受けた。</summary>
        Parried,
    }
}

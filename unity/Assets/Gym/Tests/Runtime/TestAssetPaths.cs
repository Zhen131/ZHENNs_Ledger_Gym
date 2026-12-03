namespace Gym.Tests.Runtime
{
    /// <summary>
    /// 这个类放测试程序集引用不到编辑器程序集（Gym.Editor）时，测试要写的那几个 asset 路径。
    /// 为什么单独放一份：Gym.Tests.Runtime 不引用 Gym.Editor，拿不到 BuildScript 里的常量。
    /// 路径真正的定义在 BuildScript.ImportedModelsFolder，这里的值要和它一致。
    /// </summary>
    public static class TestAssetPaths
    {
        /// <summary>观战和评估导入模型用的文件夹，例如 Assets/Gym/Models/Imported/Watch-run.onnx 就在它下面。</summary>
        public const string ImportedModelsFolder = "Assets/Gym/Models/Imported";
    }
}

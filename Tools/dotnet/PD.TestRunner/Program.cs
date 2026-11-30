using System;
using NUnit.Common;
using NUnitLite;

namespace PD.TestRunner
{
    /// <summary>EditMode 테스트(PD.Tests)를 유니티 밖에서 돌린다. 실패한 테스트의 수를 종료 코드로 낸다.</summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            var asm = typeof(PD.Tests.U2aRandomTests).Assembly;
            return new AutoRun(asm).Execute(args, new ExtendedTextWrapper(Console.Out), Console.In);
        }
    }
}

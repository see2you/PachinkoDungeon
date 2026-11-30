namespace PD.Core
{
    /// <summary>
    /// 규칙이 받는 난수. HTML 쪽 규칙 함수가 받는 <c>rand</c>(부를 때마다 0 이상 1 미만의 수를 내는 함수)와 같다.
    /// 규칙 코드는 이것만 받는다. 씨앗을 정하는 일(시간, 저장)은 부르는 쪽(PD.Game)이 한다.
    /// </summary>
    public interface IRandom
    {
        /// <summary>0 이상 1 미만의 다음 수. HTML의 <c>rand()</c> 한 번.</summary>
        double Next();
    }
}

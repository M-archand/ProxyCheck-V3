namespace ProxyCheck
{
    /// <summary>
    /// Controls whether the API is asked for a risk score
    /// </summary>
    public enum RiskLevel
    {
        /// <summary>
        /// Does not request a risk score
        /// </summary>
        Disabled = 0,

        /// <summary>
        /// Requests a risk score from 0 to 100
        /// </summary>
        Enable = 1,

        /// <summary>
        /// Requests a risk score from 0 to 100 and the attack history of the IP address
        /// </summary>
        EnableWithAttackData = 2
    }
}
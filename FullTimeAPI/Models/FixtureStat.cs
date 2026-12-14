namespace FullTimeAPI.Models
{
    /// <summary>One line of a fixture's "Additional Stats" table.</summary>
    public class FixtureStat
    {
        public string Time { get; set; }
        public string Team { get; set; }
        public string Player { get; set; }
        public string Stat { get; set; }
        public int Value { get; set; }
    }

}

namespace FullTimeAPI.Models
{
    /// <summary>
    /// One row of a FullTime statLeaders table. The site renders a fixed set of
    /// statistic columns per division; <see cref="Values"/> keeps them in page
    /// order so a column added by the FA does not shift the named fields.
    /// Named fields use the indices the scraper has always used
    /// (apps=0, goals=2, assists=4).
    /// </summary>
    public class StatLeader
    {
        public string PersonId { get; set; }
        public string Name { get; set; }
        public string Team { get; set; }
        public List<int> Values { get; set; } = new List<int>();
        public int Apps => ValueAt(0);
        public int Goals => ValueAt(2);
        public int Assists => ValueAt(4);

        private int ValueAt(int index) =>
            index < Values.Count ? Values[index] : 0;
    }

    /// <summary>The statLeaders response for one division and season.</summary>
    public class StatLeaders
    {
        public string DivisionId { get; set; }
        public string Season { get; set; }
        public string SeasonId { get; set; }
        public List<StatLeader> Rows { get; set; } = new List<StatLeader>();
    }
}

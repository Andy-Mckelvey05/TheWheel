namespace The_Wheel_Query_Tool
{
    internal class WheelSubmission
    {
        public string MovieName { get; set; } = "";
        public int ReleaseYear { get; set; }
        public string LetterboxdLink { get; set; } = "";
        public DateTime? DateWon { get; set; }


        public string DateWonDisplay()
        {
            return DateWon?.ToString("dd/MM/yyyy") ?? "";
        }
    }
}

using System.Text;
using MultiverseArcade.Core;
using TMPro;
using UnityEngine;

namespace MultiverseArcade.Nexus.Hub
{
    /// <summary>Papan fisik di samping portal: lima skor terbaik game itu. Berlaku untuk game anggota mana pun lewat gameId.</summary>
    public class ScoreBoard : MonoBehaviour
    {
        [SerializeField] private GameInfo _info;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _ranks;
        [SerializeField] private TextMeshProUGUI _scores;
        [SerializeField] private TextMeshProUGUI _dates;

        public string GameId => _info != null ? _info.id : string.Empty;
        public string ScoresText => _scores.text;

        public void Configure(GameInfo info, TextMeshProUGUI title, TextMeshProUGUI ranks, TextMeshProUGUI scores, TextMeshProUGUI dates)
        {
            _info = info;
            _title = title;
            _ranks = ranks;
            _scores = scores;
            _dates = dates;
            Refresh(null);
        }

        public void Refresh(SaveData save)
        {
            if (_info == null) return;
            _title.text = _info.displayName;
            var top = save != null ? save.GetTopScores(_info.id) : null;

            const string row = "<line-height=74>"; // sama untuk semua kolom, walau ukuran hurufnya berbeda
            var ranks = new StringBuilder(row);
            var scores = new StringBuilder(row);
            var dates = new StringBuilder(row);
            for (int i = 0; i < SaveData.TopScoreCount; i++)
            {
                bool filled = top != null && i < top.Count;
                string open = !filled ? "<color=#6A6478>" : i == 0 ? "<color=#E8C77A>" : "<color=#FFFFFF>";
                ranks.Append(open).Append(i + 1).Append("</color>\n");
                scores.Append(open).Append(filled ? top[i].score.ToString("N0", Indonesian) : "-").Append("</color>\n");
                dates.Append(filled ? ShortDate(top[i].date) : "").Append('\n');
            }
            _ranks.text = ranks.ToString();
            _scores.text = scores.ToString();
            _dates.text = dates.ToString();
        }

        // Pemisah ribuan titik, tidak bergantung bahasa Windows pemain.
        private static readonly System.Globalization.NumberFormatInfo Indonesian =
            new System.Globalization.NumberFormatInfo { NumberGroupSeparator = ".", NumberDecimalDigits = 0 };

        private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

        private static string ShortDate(string iso) =>
            System.DateTime.TryParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var d) ? $"{d.Day} {Months[d.Month - 1]}" : "";
    }
}

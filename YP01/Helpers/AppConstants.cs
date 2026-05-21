using System;

using System.Linq;



namespace YP01.Helpers

{

    public sealed class ReadingSectionOption

    {

        public ReadingSectionOption(string label, string dbValue)

        {

            Label = label;

            DbValue = dbValue;

        }



        public string Label { get; }

        public string DbValue { get; }



        public override string ToString() => Label;

    }



    public static class AppConstants

    {

        public const string AppTitle = "Читай, Пиши и не спеши®";



        /// <summary>Разделы списка чтения: подпись в UI → значение в БД (CHECK constraint).</summary>

        public static readonly ReadingSectionOption[] ReadingSections =

        {

            new ReadingSectionOption("В планах", "wishlist"),

            new ReadingSectionOption("Читаю", "reading"),

            new ReadingSectionOption("Прочитано", "finished"),

            new ReadingSectionOption("Заброшено", "abandoned")

        };



        public const string StatusPending = "Pending";

        public const string StatusApproved = "Approved";

        public const string StatusRejected = "Rejected";



        public const string TargetBook = "Book";

        public const string TargetUser = "User";

        public const string TargetReview = "Review";

        public const string TargetAuthor = "Author";



        public const string FrozenReviewPrefix = "[ЗАМОРОЖЕНО] ";



        public static string NormalizeReadingSection(string section)

        {

            if (string.IsNullOrWhiteSpace(section))

                return null;



            section = section.Trim();

            const string comboPrefix = "System.Windows.Controls.ComboBoxItem:";

            if (section.StartsWith(comboPrefix, StringComparison.Ordinal))

                section = section.Substring(comboPrefix.Length).Trim();



            var option = ReadingSections.FirstOrDefault(s =>

                string.Equals(s.Label, section, StringComparison.OrdinalIgnoreCase)

                || string.Equals(s.DbValue, section, StringComparison.OrdinalIgnoreCase));



            return option?.DbValue;

        }



        public static string GetReadingSectionLabel(string dbValue)

        {

            if (string.IsNullOrWhiteSpace(dbValue))

                return "—";



            var option = ReadingSections.FirstOrDefault(s =>

                string.Equals(s.DbValue, dbValue, StringComparison.OrdinalIgnoreCase));



            return option?.Label ?? dbValue;

        }



        /// <summary>Тип цели жалобы для INSERT (должен совпадать с CHECK в dbo.Complaints).</summary>

        public static string NormalizeComplaintTargetType(string targetType)

        {

            if (string.Equals(targetType, TargetAuthor, StringComparison.OrdinalIgnoreCase))

                return TargetUser;



            return targetType;

        }

    }

}



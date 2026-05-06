using System.Collections.Generic;

using System.ComponentModel;

using System.Runtime.CompilerServices;



namespace DotaCounterPicker.Models

{

    /// <summary>

    /// Вспомогательный класс для хранения имени и URL картинки сущности (герой/предмет).

    /// Реализует INotifyPropertyChanged для корректного биндинга в WPF.

    /// </summary>

    public class EntityDetails : INotifyPropertyChanged

    {

        private string _name;

        private string _imageUrl;

        private string _primaryAttr;

        private string _attackType;

        private List<string> _roles;



        public string Name

        {

            get => _name;

            set { _name = value; OnPropertyChanged(); }

        }



        public string ImageUrl

        {

            get => _imageUrl;

            set { _imageUrl = value; OnPropertyChanged(); }

        }



        public string PrimaryAttr

        {

            get => _primaryAttr;

            set { _primaryAttr = value; OnPropertyChanged(); }

        }



        public string AttackType

        {

            get => _attackType;

            set { _attackType = value; OnPropertyChanged(); }

        }



        public List<string> Roles

        {

            get => _roles;

            set { _roles = value; OnPropertyChanged(); OnPropertyChanged(nameof(RolesString)); }

        }



        /// <summary>

        /// Роли через запятую для отображения в UI.

        /// </summary>

        public string RolesString => _roles != null && _roles.Count > 0

            ? string.Join(", ", _roles)

            : "—";



        public event PropertyChangedEventHandler PropertyChanged;



        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)

        {

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        }

    }

}
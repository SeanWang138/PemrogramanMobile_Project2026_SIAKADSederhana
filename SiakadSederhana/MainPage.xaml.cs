using SiakadSederhana.Services;

namespace SiakadSederhana
{
    public partial class MainPage : ContentPage
    {
        public MainPage()
        {
            InitializeComponent();
        }

        protected override bool OnBackButtonPressed()
        {
            var nav = IPlatformApplication.Current?.Services.GetService<AppNavigationService>();
            if (nav is not null && nav.CobaKembali())
                return true;

            return base.OnBackButtonPressed();
        }
    }
}

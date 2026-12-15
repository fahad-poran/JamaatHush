using System;
using System.Collections.Generic;

namespace JamaatHush.Core
{
    // Bangladesh's 64 districts and their approximate centres (enough for waqto +-1 minute).
    public static class Locations
    {
        public class City
        {
            public string Name; public double Lat, Lon;
            public City(string name, double lat, double lon) { Name = name; Lat = lat; Lon = lon; }
        }

        public static readonly City[] All = new City[]
        {
            new City("Bagerhat", 22.6516, 89.7859),
            new City("Bandarban", 22.1953, 92.2184),
            new City("Barguna", 22.0953, 90.1121),
            new City("Barishal", 22.7010, 90.3535),
            new City("Bhola", 22.6859, 90.6482),
            new City("Bogura", 24.8465, 89.3773),
            new City("Brahmanbaria", 23.9571, 91.1119),
            new City("Chandpur", 23.2333, 90.6712),
            new City("Chapainawabganj", 24.5965, 88.2775),
            new City("Chattogram", 22.3569, 91.7832),
            new City("Chuadanga", 23.6402, 88.8418),
            new City("Cox's Bazar", 21.4272, 91.9846),
            new City("Cumilla", 23.4607, 91.1809),
            new City("Dhaka", 23.8103, 90.4125),
            new City("Dinajpur", 25.6217, 88.6354),
            new City("Faridpur", 23.6070, 89.8429),
            new City("Feni", 23.0159, 91.3976),
            new City("Gaibandha", 25.3288, 89.5286),
            new City("Gazipur", 23.9999, 90.4203),
            new City("Gopalganj", 23.0051, 89.8266),
            new City("Habiganj", 24.3745, 91.4155),
            new City("Jamalpur", 24.9375, 89.9372),
            new City("Jashore", 23.1664, 89.2081),
            new City("Jhalokathi", 22.6406, 90.1987),
            new City("Jhenaidah", 23.5448, 89.1539),
            new City("Joypurhat", 25.0947, 89.0227),
            new City("Khagrachhari", 23.1194, 91.9847),
            new City("Khulna", 22.8456, 89.5403),
            new City("Kishoreganj", 24.4449, 90.7766),
            new City("Kurigram", 25.8072, 89.6295),
            new City("Kushtia", 23.9013, 89.1206),
            new City("Lakshmipur", 22.9447, 90.8282),
            new City("Lalmonirhat", 25.9923, 89.2847),
            new City("Madaripur", 23.1640, 90.1897),
            new City("Magura", 23.4873, 89.4198),
            new City("Manikganj", 23.8617, 90.0003),
            new City("Meherpur", 23.7622, 88.6318),
            new City("Moulvibazar", 24.4829, 91.7774),
            new City("Munshiganj", 23.5422, 90.5305),
            new City("Mymensingh", 24.7471, 90.4203),
            new City("Naogaon", 24.7936, 88.9316),
            new City("Narail", 23.1725, 89.5127),
            new City("Narayanganj", 23.6238, 90.5000),
            new City("Narsingdi", 23.9322, 90.7151),
            new City("Natore", 24.4206, 89.0003),
            new City("Netrokona", 24.8103, 90.7279),
            new City("Nilphamari", 25.9318, 88.8560),
            new City("Noakhali", 22.8696, 91.0994),
            new City("Pabna", 24.0051, 89.2359),
            new City("Panchagarh", 26.3411, 88.5542),
            new City("Patuakhali", 22.3596, 90.3299),
            new City("Pirojpur", 22.5841, 89.9720),
            new City("Rajbari", 23.7574, 89.6445),
            new City("Rajshahi", 24.3745, 88.6042),
            new City("Rangamati", 22.6533, 92.1735),
            new City("Rangpur", 25.7439, 89.2752),
            new City("Satkhira", 22.7185, 89.0705),
            new City("Shariatpur", 23.2423, 90.4348),
            new City("Sherpur", 25.0205, 90.0153),
            new City("Sirajganj", 24.4534, 89.7007),
            new City("Sunamganj", 25.0658, 91.3950),
            new City("Sylhet", 24.8949, 91.8687),
            new City("Tangail", 24.2513, 89.9167),
            new City("Thakurgaon", 26.0337, 88.4616)
        };

        public static City Find(string name)
        {
            if (!string.IsNullOrEmpty(name))
                foreach (City c in All)
                    if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        public static City Dhaka { get { return Find("Dhaka"); } }
    }
}

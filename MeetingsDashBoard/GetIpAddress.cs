using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    static public class GetIpAddress
    {
        static private string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).ToString() + "\\MeetingsDashBoard\\" + "ip_address.txt";
        static public string GetIpAddressFromAppData()
        {
            try
            {
                using (StreamReader sr = new StreamReader(appDataPath))
                {
                    return sr.ReadLine();
                }
            }
            catch (FileNotFoundException) { ThemedMessageBox.Show("На найден файл подгрузки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error); return "0.0.0.0"; }
            catch (DirectoryNotFoundException) { ThemedMessageBox.Show("На найден файл подгрузки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error); return "0.0.0.0"; }
        }
    }
}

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
            catch (DirectoryNotFoundException) { ThemedMessageBox.Show("На найдена директория файла подгрузки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error); return "0.0.0.0"; }
        }

        static public string GetIcoPath()
        {
            try
            {
                string icoPath = "/planer_icon.ico";
                if(File.Exists(Application.StartupPath + icoPath))
                {
                    return icoPath;
                }
                else
                {
                    throw new FileNotFoundException();
                }

            }
            catch (FileNotFoundException) { ThemedMessageBox.Show("На найден файл иконки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error); return "0.0.0.0"; }
            catch (DirectoryNotFoundException) { ThemedMessageBox.Show("На найдена директория файла иконки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error); return "0.0.0.0"; }
        }

        static public string GetLogPath()
        {
            try
            {
                string path = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string pathFolder = path + "\\MeetingsDashBoard\\log";
                if (Directory.Exists(pathFolder))
                {
                    return pathFolder;
                }
                else
                {
                    Directory.CreateDirectory(pathFolder);
                    return pathFolder;
                }
            }
            catch (DirectoryNotFoundException) { 
                ThemedMessageBox.Show("На найдена директория файла иконки!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return "";
            }
            catch (Exception)
            {
                ThemedMessageBox.Show("Ошибка!", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return "";
            }
        }
    }
}

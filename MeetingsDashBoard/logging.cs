using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    public class logging
    {
        public string logPath = GetIpAddress.GetLogPath();
        public void makeLog(string formName, string data, bool Err)
        {
            try
            {
                DateTime today = DateTime.Today;
                string logFilePath = logPath + "\\log_" + today.ToShortDateString() + ".txt";
                if (!File.Exists(logFilePath))
                {
                    File.Create(logFilePath);
                }
                using (StreamWriter writer = new StreamWriter(logFilePath, true))
                {
                    if (!Err)
                    {
                        writer.WriteLine("INFO ---- " + DateTime.Now.ToString() + " " + formName + ": " + data);
                    }
                    else
                    {
                        writer.WriteLine("ERR ---- " + DateTime.Now.ToString() + " " + formName + ": " + data);
                    }
                }
            }
            catch (Exception ex) {ThemedMessageBox.Show($"{ex.Message}", "Ошибка!", MessageBoxButtons.OK, MessageBoxIcon.Error);}
        }
    }
}

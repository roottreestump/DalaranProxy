// Copyright (c) CypherCore <http://github.com/CypherCore> All rights reserved.
// Licensed under the GNU GENERAL PUBLIC LICENSE. See LICENSE file in the project root for full license information.

using Framework.Constants;
using Framework.Logging;
using Framework.Web;
using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;

namespace BNetServer
{
    public class LoginServiceManager : Singleton<LoginServiceManager>
    {
        FormInputs formInputs;
        IPEndPoint externalAddress;
        IPEndPoint localAddress;

        LoginServiceManager() 
        {
            formInputs = new FormInputs();
        }

        public void Initialize()
        {
            const int MaxPort = 0xFFFF;
            const int DefaultRestPort = 8081;
            const int MaxEmailLength = 320;
            const int MaxPasswordLength = 16;

            int port = Framework.Settings.RestPort;
            if (port < 0 || port > MaxPort)
            {
                Log.Print(LogType.Error, $"Specified login service port ({port}) out of allowed range (1-65535), defaulting to 8081");
                port = DefaultRestPort;
            }

            string configuredAddress = Framework.Settings.ExternalAddress;
            IPAddress address;
            if (!IPAddress.TryParse(configuredAddress, out address))
            {
                Log.Print(LogType.Error, $"Could not resolve LoginREST.ExternalAddress {configuredAddress}");
                return;
            }
            externalAddress = new IPEndPoint(address, port);

            configuredAddress = "127.0.0.1";
            if (!IPAddress.TryParse(configuredAddress, out address))
            {
                Log.Print(LogType.Error, $"Could not resolve local address.");
                return;
            }
            localAddress = new IPEndPoint(address, port);

            formInputs.Type = "LOGIN_FORM";

            var input = new FormInput();
            input.Id = "account_name";
            input.Type = "text";
            input.Label = "E-mail";
            input.MaxLength = MaxEmailLength;
            formInputs.Inputs.Add(input);

            input = new FormInput();
            input.Id = "password";
            input.Type = "password";
            input.Label = "Password";
            input.MaxLength = MaxPasswordLength;
            formInputs.Inputs.Add(input);

            input = new FormInput();
            input.Id = "log_in_submit";
            input.Type = "submit";
            input.Label = "Log In";
            formInputs.Inputs.Add(input);
        }

        public IPEndPoint GetAddressForClient(IPAddress address)
        {
            if (IPAddress.IsLoopback(address))
                return localAddress;

            return externalAddress;
        }

        public FormInputs GetFormInput()
        {
            return formInputs;
        }
    }

    public enum ServiceRequirement
    {
        Unauthorized,
        LoggedIn,
        Always,
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ServiceAttribute : Attribute
    {
        public ServiceRequirement Requirement { get; set; }
        public OriginalHash ServiceHash { get; set; }
        public uint MethodId { get; set; }

        public ServiceAttribute(ServiceRequirement requirement, OriginalHash serviceHash, uint methodId)
        {
            Requirement = requirement;
            ServiceHash = serviceHash;
            MethodId = methodId;
        }
    }
}

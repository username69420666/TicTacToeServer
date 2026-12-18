using UnityEngine;
using UnityEngine.Assertions;
using Unity.Collections;
using Unity.Networking.Transport;
using System.Text;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;

public class NetworkServer : MonoBehaviour
{
    [SerializeField] NetworkHandler networkHandler;

    public NetworkDriver networkDriver;
    private NativeList<NetworkConnection> networkConnections;

    NetworkPipeline reliableAndInOrderPipeline;
    NetworkPipeline nonReliableNotInOrderedPipeline;

    const ushort NetworkPort = 9001;

    const int MaxNumberOfClientConnections = 1000;

    public Dictionary<string, NetworkConnection> idToConnectionLookup;
    public Dictionary<NetworkConnection, string> connectionToIDLookup;

    public Dictionary<string, List<NetworkConnection>> roomLookup;

    void Start()
    {
        idToConnectionLookup = new Dictionary<string, NetworkConnection>();
        connectionToIDLookup = new Dictionary<NetworkConnection, string>();

        roomLookup = new Dictionary<string, List<NetworkConnection>>();

        networkDriver = NetworkDriver.Create();
        reliableAndInOrderPipeline = networkDriver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
        nonReliableNotInOrderedPipeline = networkDriver.CreatePipeline(typeof(FragmentationPipelineStage));
        NetworkEndpoint endpoint = NetworkEndpoint.AnyIpv4;
        endpoint.Port = NetworkPort;

        int error = networkDriver.Bind(endpoint);
        if (error != 0)
            Debug.Log("Failed to bind to port " + NetworkPort);
        else
            networkDriver.Listen();

        networkConnections = new NativeList<NetworkConnection>(MaxNumberOfClientConnections, Allocator.Persistent);
    }

    void OnDestroy()
    {
        networkDriver.Dispose();
        networkConnections.Dispose();
    }

    void Update()
    {
        #region Check Input and Send Msg

        if (Input.GetKeyDown(KeyCode.A))
        {
            for (int i = 0; i < networkConnections.Length; i++)
            {
                SendMessageToClient("Hello client's world, sincerely your network server", networkConnections[i]);
            }
        }

        #endregion

        networkDriver.ScheduleUpdate().Complete();

        #region Remove Unused Connections

        for (int i = 0; i < networkConnections.Length; i++)
        {
            if (!networkConnections[i].IsCreated)
            {
                networkConnections.RemoveAtSwapBack(i);
                i--;
            }
        }

        #endregion

        #region Accept New Connections

        while (AcceptIncomingConnection())
        {
            Debug.Log("Accepted a client connection");
        }

        #endregion

        #region Manage Network Events

        DataStreamReader streamReader;
        NetworkPipeline pipelineUsedToSendEvent;
        NetworkEvent.Type networkEventType;

        for (int i = 0; i < networkConnections.Length; i++)
        {
            if (!networkConnections[i].IsCreated)
                continue;

            while (PopNetworkEventAndCheckForData(networkConnections[i], out networkEventType, out streamReader, out pipelineUsedToSendEvent))
            {
                if (pipelineUsedToSendEvent == reliableAndInOrderPipeline)
                    Debug.Log("Network event from: reliableAndInOrderPipeline");
                else if (pipelineUsedToSendEvent == nonReliableNotInOrderedPipeline)
                    Debug.Log("Network event from: nonReliableNotInOrderedPipeline");

                switch (networkEventType)
                {
                    case NetworkEvent.Type.Data:
                        int sizeOfDataBuffer = streamReader.ReadInt();
                        NativeArray<byte> buffer = new NativeArray<byte>(sizeOfDataBuffer, Allocator.Persistent);
                        streamReader.ReadBytes(buffer);
                        byte[] byteBuffer = buffer.ToArray();
                        string msg = Encoding.Unicode.GetString(byteBuffer);
                        ProcessReceivedMsg(networkConnections[i], msg);
                        buffer.Dispose();
                        break;
                    case NetworkEvent.Type.Disconnect:
                        Debug.Log("Client has disconnected from server");

                        idToConnectionLookup.Remove(connectionToIDLookup[networkConnections[i]]);
                        connectionToIDLookup.Remove(networkConnections[i]);

                        networkConnections[i] = default(NetworkConnection);
                        break;
                }
            }
        }

        #endregion
    }

    private bool AcceptIncomingConnection()
    {
        NetworkConnection connection = networkDriver.Accept();
        if (connection == default(NetworkConnection))
            return false;

        networkConnections.Add(connection);
        return true;
    }

    private bool PopNetworkEventAndCheckForData(NetworkConnection networkConnection, out NetworkEvent.Type networkEventType, out DataStreamReader streamReader, out NetworkPipeline pipelineUsedToSendEvent)
    {
        networkEventType = networkConnection.PopEvent(networkDriver, out streamReader, out pipelineUsedToSendEvent);

        if (networkEventType == NetworkEvent.Type.Empty)
            return false;
        return true;
    }

    private void ProcessReceivedMsg(NetworkConnection networkConnection, string msg)
    {
        networkHandler.Handle(networkConnection, msg);
        // No reference to sender by default, crying.
        //for (int i = 0; i < networkConnections.Length; i++)
        //{
        //    if (networkConnections[i] != networkConnection)
        //        SendMessageToClient(msg, networkConnections[i]);
        //}
        //Debug.Log("Msg received = " + msg);
    }

    public void SendMessageToClient(string msg, NetworkConnection networkConnection)
    {
        byte[] msgAsByteArray = Encoding.Unicode.GetBytes(msg);
        NativeArray<byte> buffer = new NativeArray<byte>(msgAsByteArray, Allocator.Persistent);

        DataStreamWriter streamWriter;
        networkDriver.BeginSend(reliableAndInOrderPipeline, networkConnection, out streamWriter);
        streamWriter.WriteInt(buffer.Length);
        streamWriter.WriteBytes(buffer);
        networkDriver.EndSend(streamWriter);

        buffer.Dispose();
    }


    public bool CreateAccount(string userName, string passWord, NetworkConnection networkConnection)
    {
        string line;
        if (File.Exists("accountList.txt"))
            using (StreamReader reader = new StreamReader("accountList.txt"))
            {
                while ((line = reader.ReadLine()) != null)
                {
                    string[] variables = line.Split(',');
                    if (variables[0] == userName)
                    {
                        SendMessageToClient("CreateAccountFailure", networkConnection);
                        return false;
                    }
                }
            }
        using (StreamWriter writer = new StreamWriter("accountList.txt", true))
        {
            writer.WriteLine($"{userName},{passWord}");
        }
        SendMessageToClient("CreateAccountSuccess", networkConnection);
        return true;
    }

    public bool Login(string userName, string passWord, NetworkConnection networkConnection)
    {
        string line;
        if (File.Exists("accountList.txt"))
            using (StreamReader reader = new StreamReader("accountList.txt"))
            {
                while ((line = reader.ReadLine()) != null)
                {
                    string[] variables = line.Split(',');
                    if (userName == variables[0])
                        if (passWord == variables[1])
                        {
                            if (!idToConnectionLookup.ContainsKey(userName))
                            {
                                idToConnectionLookup.Add(userName, networkConnection);
                                connectionToIDLookup.Add(networkConnection, userName);
                                SendMessageToClient("LoginSuccess", networkConnection);
                                return true;
                            }
                            SendMessageToClient("LoginFailure", networkConnection);
                            return false;
                        }
                        else
                        {
                            SendMessageToClient("LoginFailure", networkConnection);
                            return false;
                        }
                }
            }
        SendMessageToClient("LoginFailure", networkConnection);
        return false;
        // Go through list of accounts
        // check if username exists
        // if username exists; check password
        // if password correct, continue
    }
}

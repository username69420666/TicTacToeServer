using UnityEngine;
using Unity.Networking.Transport;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;

public class NetworkHandler : MonoBehaviour
{
    [SerializeField] NetworkServer networkServer;
    public void Handle(NetworkConnection networkConnection, string msg)
    {
        string[] msgArray = msg.Split(',');

        switch (msgArray[0])
        {
            case "CreateAccount":
                string newUserName = msgArray[1];
                string newPassWord = msgArray[2];

                networkServer.CreateAccount(newUserName, newPassWord, networkConnection);
                break;
            case "Login":
                string loginUserName = msgArray[1];
                string loginPassWord = msgArray[2];

                networkServer.Login(loginUserName, loginPassWord, networkConnection);
                break;
            
            case "JoinRoom":
                string roomCode = msgArray[1];

                if (!networkServer.roomLookup.ContainsKey(roomCode))
                    networkServer.roomLookup.Add(roomCode, new List<NetworkConnection>());
                networkServer.roomLookup[roomCode].Add(networkConnection);

                if (networkServer.roomLookup[roomCode].Count == 2)
                {
                    for (int i = 0; i < networkServer.roomLookup[roomCode].Count; i++)
                        networkServer.SendMessageToClient($"StartGame", networkServer.roomLookup[roomCode][i]);
                    networkServer.SendMessageToClient($"YourTurn", networkServer.roomLookup[roomCode][0]);
                }
                else if (networkServer.roomLookup[roomCode].Count > 2)
                {
                    networkServer.SendMessageToClient($"StartGame", networkConnection);
                    networkServer.SendMessageToClient($"Spectate", networkConnection);

                    networkServer.SendMessageToClient($"SyncRequest", networkServer.roomLookup[roomCode][0]);
                }
                break;
            case "LeaveRoom":
                string oldRoomCode = msgArray[1];

                if (networkServer.roomLookup[oldRoomCode][0] == networkConnection || networkServer.roomLookup[oldRoomCode][1] == networkConnection)
                    for (int i = 0; i < networkServer.roomLookup[oldRoomCode].Count; i++)
                        networkServer.SendMessageToClient($"LobbyLeft", networkServer.roomLookup[oldRoomCode][i]);
                networkServer.roomLookup[oldRoomCode].Remove(networkConnection);
                break;

            case "PlaySquare":
                string playedRoomName = msgArray[1];
                string squareChanged = msgArray[2];

                for (int i = 0; i < networkServer.roomLookup[playedRoomName].Count; i++)
                {
                    if (networkConnection == networkServer.roomLookup[playedRoomName][0])
                    {
                        networkServer.SendMessageToClient($"YourTurn", networkServer.roomLookup[playedRoomName][1]);
                        networkServer.SendMessageToClient($"ChangeSquare,{squareChanged},X", networkServer.roomLookup[playedRoomName][i]);
                    }
                    else if (networkConnection == networkServer.roomLookup[playedRoomName][1])
                    {
                        networkServer.SendMessageToClient($"YourTurn", networkServer.roomLookup[playedRoomName][0]);
                        networkServer.SendMessageToClient($"ChangeSquare,{squareChanged},O", networkServer.roomLookup[playedRoomName][i]);
                    }
                }
                break;
            case "SentSyncState":
                for (int i = 0; i < networkServer.roomLookup[msgArray[1]].Count; i++)
                    networkServer.SendMessageToClient($"Sync,{msgArray[2]},{msgArray[3]},{msgArray[4]},{msgArray[5]},{msgArray[6]},{msgArray[7]},{msgArray[8]},{msgArray[9]}, {msgArray[10]}", networkServer.roomLookup[msgArray[1]][i]);
                break;
            case "SendMessage":
                string userName = networkServer.connectionToIDLookup[networkConnection];
                string sentRoomName = msgArray[1];
                string messageText = msgArray[2];

                if (networkConnection == networkServer.roomLookup[sentRoomName][0])
                    for (int i = 0; i < networkServer.roomLookup[sentRoomName].Count; i++)
                        networkServer.SendMessageToClient($"DisplayP1Mesage,{userName}: {messageText}", networkServer.roomLookup[sentRoomName][i]);
                else if (networkConnection == networkServer.roomLookup[sentRoomName][1])
                    for (int i = 0; i < networkServer.roomLookup[sentRoomName].Count; i++)
                        networkServer.SendMessageToClient($"DisplayP2Mesage,{userName}: {messageText}", networkServer.roomLookup[sentRoomName][i]);
                break;
        }
    }
}
